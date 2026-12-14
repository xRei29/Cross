using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Contracts;

namespace Api.Tests;

// Єдиний формат помилок: application/problem+json зі status і title для 400, 404 і 409
public class ProblemDetailsTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public ProblemDetailsTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)expected, json.GetProperty("status").GetInt32());
        Assert.True(json.TryGetProperty("title", out _));
        return json;
    }

    [Fact]
    public async Task InvalidBody_Returns400_WithProblemDetailsAndErrors()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/orders",
            new SaveOrderRequest("", [new SaveOrderLineRequest("P-1", "Мишка", 10m, 1)]));

        var json = await ReadProblemAsync(response, HttpStatusCode.BadRequest);

        Assert.Equal(JsonValueKind.Object, json.GetProperty("errors").ValueKind);
    }

    [Fact]
    public async Task MissingOrder_Returns404_WithProblemDetails()
    {
        var response = await _client.GetAsync("/api/v1/orders/no-such-id");

        var json = await ReadProblemAsync(response, HttpStatusCode.NotFound);

        Assert.Contains("no-such-id", json.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task DomainViolation_Returns409_WithProblemDetails()
    {
        var created = await _client.PostAsJsonAsync("/api/v1/orders",
            new SaveOrderRequest("CUST-001", [new SaveOrderLineRequest("P-1", "Мишка", 10m, 1)]));
        var order = await created.Content.ReadFromJsonAsync<OrderResponse>();

        await _client.PostAsync($"/api/v1/orders/{order!.Id}/confirm", null);
        var second = await _client.PostAsync($"/api/v1/orders/{order.Id}/confirm", null);

        await ReadProblemAsync(second, HttpStatusCode.Conflict);
    }
}
