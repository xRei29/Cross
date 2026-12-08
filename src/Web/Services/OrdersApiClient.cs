using Contracts;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Web.Contracts;

namespace Web.Services;

// Типізований клієнт: єдине місце, де Web знає HTTP-маршрути Api і формат JSON.
public sealed class OrdersApiClient(HttpClient http)
{
    public static string Describe(HttpRequestException ex) =>
        ex.StatusCode is { } code
            ? $"Сервер повернув {(int)code}."
            : "Api недоступний. Перевірте, чи запущено src/Api.";

    public static string BuildListUrl(OrdersQuery query)
    {
        var parts = new List<string> { $"page={query.Page}", $"pageSize={query.PageSize}" };

        if (!string.IsNullOrWhiteSpace(query.Search))
            parts.Add($"search={Uri.EscapeDataString(query.Search.Trim())}");

        if (!string.IsNullOrWhiteSpace(query.Sort))
        {
            parts.Add($"sort={Uri.EscapeDataString(query.Sort)}");
            if (query.Desc)
                parts.Add("desc=true");
        }

        return "api/orders?" + string.Join("&", parts);
    }

    // Читання: недоступний Api або код помилки дають HttpRequestException, його ловить сторінка
    public async Task<PagedResponse<OrderResponse>> ListAsync(OrdersQuery query, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<PagedResponse<OrderResponse>>(BuildListUrl(query), ct)
        ?? new PagedResponse<OrderResponse>([], 0, query.Page, query.PageSize);

    // 404 тут не виняток, а відповідь "такого немає" (null)
    public async Task<OrderResponse?> FindAsync(string id, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/orders/{Uri.EscapeDataString(id)}", ct);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OrderResponse>(ct);
    }

    public Task<ApiResult> CreateAsync(SaveOrderRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/orders", request, ct);

    public Task<ApiResult> UpdateAsync(string id, SaveOrderRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/orders/{Uri.EscapeDataString(id)}", request, ct);

    public Task<ApiResult> DeleteAsync(string id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"api/orders/{Uri.EscapeDataString(id)}", null, ct);

    public Task<ApiResult> ConfirmAsync(string id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, $"api/orders/{Uri.EscapeDataString(id)}/confirm", null, ct);

    // Запис: усі відповіді Api перетворюються на ApiResult, який сторінка просто показує
    private async Task<ApiResult> SendAsync(HttpMethod method, string url, object? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);
            if (body is not null)
                request.Content = JsonContent.Create(body, body.GetType());

            using var response = await http.SendAsync(request, ct);

            if (response.IsSuccessStatusCode)
                return new ApiResult(true);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new ApiResult(false, "Запис не знайдено — можливо, його вже видалили.");

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var problem = await ReadProblemAsync(response, ct);
                return new ApiResult(false, "Дані не пройшли перевірку.", problem?.Errors);
            }

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                // Конфлікт бізнес-правила: окреме загальне повідомлення, а не помилка поля
                var problem = await ReadProblemAsync(response, ct);
                return new ApiResult(false, problem?.Detail ?? problem?.Title ?? "Операція суперечить бізнес-правилам.");
            }

            return new ApiResult(false, $"Сервер повернув {(int)response.StatusCode}.");
        }
        catch (HttpRequestException ex)
        {
            return new ApiResult(false, Describe(ex));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // не наше скасування, а тайм-аут HttpClient
            return new ApiResult(false, "Api не відповів вчасно. Спробуйте ще раз.");
        }
    }

    private static async Task<ProblemResponse?> ReadProblemAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemResponse>(ct);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;   // тіло порожнє або не JSON
        }
    }
}
