using System.Net;
using Contracts;
using Web.Contracts;
using Web.Services;

namespace Web.Tests;

// Додаткове 4: перевіряємо, що скасований токен справді перериває запит
public class CancellationTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }

    // Api, який "зависає", поки запит не скасують
    private static OrdersApiClient HangingClient()
    {
        var handler = new StubHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        return new OrdersApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://stub.test/") });
    }

    private static SaveOrderRequest Sample() =>
        new("CUST-001", [new SaveOrderLineRequest("P-1", "Мишка", 100m, 2)]);

    [Fact]
    public async Task List_Cancelled_ThrowsOperationCanceled()
    {
        using var cts = new CancellationTokenSource();
        var task = HangingClient().ListAsync(new OrdersQuery(), cts.Token);

        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    [Fact]
    public async Task Create_Cancelled_PropagatesCancellation_NotApiResult()
    {
        using var cts = new CancellationTokenSource();
        var task = HangingClient().CreateAsync(Sample(), cts.Token);

        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    [Fact]
    public async Task Create_Timeout_ReturnsFriendlyMessage()
    {
        // Скасування не від нас (тайм-аут HttpClient): це не виняток, а повідомлення
        var handler = new StubHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new TaskCanceledException("timeout")));
        var client = new OrdersApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://stub.test/") });

        var result = await client.CreateAsync(Sample());

        Assert.False(result.Ok);
        Assert.Contains("не відповів вчасно", result.Message);
    }
}
