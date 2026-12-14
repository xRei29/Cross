using System.Net;
using System.Text;
using Contracts;
using Web.Contracts;
using Web.Services;

namespace Web.Tests;

// Клієнт перевіряємо без справжнього Api: підміняємо HTTP-відповіді заглушкою
public class OrdersApiClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }

    private static OrdersApiClient ClientReturning(
        HttpStatusCode status, string? json = null, string mediaType = "application/json")
    {
        var handler = new StubHandler((_, _) =>
        {
            var response = new HttpResponseMessage(status);
            if (json is not null)
                response.Content = new StringContent(json, Encoding.UTF8, mediaType);
            return Task.FromResult(response);
        });

        return new OrdersApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://stub.test/") });
    }

    private static SaveOrderRequest Sample() =>
        new("CUST-001", [new SaveOrderLineRequest("P-1", "Мишка", 100m, 2)]);

    [Fact]
    public async Task Create_Success_ReturnsOk()
    {
        var result = await ClientReturning(HttpStatusCode.Created).CreateAsync(Sample());

        Assert.True(result.Ok);
    }

    [Fact]
    public async Task Create_400_ReturnsFieldErrors()
    {
        const string json = """{"title":"One or more validation errors occurred.","status":400,"errors":{"CustomerId":["Ідентифікатор клієнта обов'язковий."]}}""";

        var result = await ClientReturning(HttpStatusCode.BadRequest, json, "application/problem+json")
            .CreateAsync(Sample());

        Assert.False(result.Ok);
        Assert.Equal("Дані не пройшли перевірку.", result.Message);
        Assert.NotNull(result.Errors);
        Assert.Equal("Ідентифікатор клієнта обов'язковий.", result.Errors!["CustomerId"][0]);
    }

    [Fact]
    public async Task Update_404_ReturnsNotFoundMessage()
    {
        var result = await ClientReturning(HttpStatusCode.NotFound).UpdateAsync("NO-SUCH", Sample());

        Assert.False(result.Ok);
        Assert.Contains("не знайдено", result.Message);
    }

    [Fact]
    public async Task Update_409_ReturnsDomainConflictMessage()
    {
        const string json = """{"title":"Порушено бізнес-правило.","status":409,"detail":"Замовлення ORD-003 у статусі Confirmed, змінювати його не можна."}""";

        var result = await ClientReturning(HttpStatusCode.Conflict, json, "application/problem+json")
            .UpdateAsync("ORD-003", Sample());

        Assert.False(result.Ok);
        Assert.Equal("Замовлення ORD-003 у статусі Confirmed, змінювати його не можна.", result.Message);
        Assert.Null(result.Errors);
    }

    [Fact]
    public async Task Create_500_ReturnsStatusMessage()
    {
        var result = await ClientReturning(HttpStatusCode.InternalServerError).CreateAsync(Sample());

        Assert.False(result.Ok);
        Assert.Equal("Сервер повернув 500.", result.Message);
    }

    [Fact]
    public async Task Create_ApiUnavailable_ReturnsFriendlyMessage()
    {
        var handler = new StubHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("connection refused")));
        var client = new OrdersApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://stub.test/") });

        var result = await client.CreateAsync(Sample());

        Assert.False(result.Ok);
        Assert.Contains("Api недоступний", result.Message);
    }

    [Fact]
    public async Task Find_404_ReturnsNull()
    {
        var order = await ClientReturning(HttpStatusCode.NotFound).FindAsync("NO-SUCH");

        Assert.Null(order);
    }

    [Fact]
    public async Task List_ParsesPagedResponse()
    {
        const string json = """{"items":[{"id":"ORD-001","customerId":"CUST-002","status":"Draft","createdAt":"2026-11-30T10:00:00+00:00","lines":[{"productId":"P-1","name":"Мишка","price":100.0,"quantity":2,"lineTotal":200.0}],"total":200.0}],"total":1,"page":1,"pageSize":10}""";

        var page = await ClientReturning(HttpStatusCode.OK, json).ListAsync(new OrdersQuery());

        Assert.Equal(1, page.Total);
        Assert.Single(page.Items);
        Assert.Equal("ORD-001", page.Items[0].Id);
        Assert.Equal(200m, page.Items[0].Total);
        Assert.Single(page.Items[0].Lines);
    }

    [Fact]
    public void BuildListUrl_Default_HasOnlyPaging()
    {
        Assert.Equal("api/v1/orders?page=1&pageSize=10", OrdersApiClient.BuildListUrl(new OrdersQuery()));
    }

    [Fact]
    public void BuildListUrl_WithSearchAndSort_EscapesAndAddsParameters()
    {
        var url = OrdersApiClient.BuildListUrl(new OrdersQuery("a b", "total", true, 2, 5));

        Assert.Equal("api/v1/orders?page=2&pageSize=5&search=a%20b&sort=total&desc=true", url);
    }

    [Fact]
    public void EditModel_ToRequest_TrimsValues()
    {
        var model = new OrderEditModel
        {
            CustomerId = " CUST-001 ",
            Lines = [new OrderLineEditModel { ProductId = " P-1 ", Name = " Мишка ", Price = 100m, Quantity = 2 }]
        };

        var request = model.ToRequest();

        Assert.Equal("CUST-001", request.CustomerId);
        Assert.Equal("P-1", request.Lines[0].ProductId);
        Assert.Equal("Мишка", request.Lines[0].Name);
        Assert.Equal(200m, model.Total);
    }
}
