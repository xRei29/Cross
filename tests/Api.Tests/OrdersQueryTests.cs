using System.Net;
using System.Net.Http.Json;
using Contracts;
using Microsoft.AspNetCore.Http;

namespace Api.Tests;

public class OrdersQueryTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public OrdersQueryTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task List_SortByTotalDescending_IsOrderedByTotal()
    {
        var page = await _client.GetFromJsonAsync<PagedResponse<OrderResponse>>(
            "/api/v1/orders?sort=total&desc=true&pageSize=100");

        Assert.NotNull(page);
        Assert.True(page!.Items.Count >= 2);
        for (int i = 1; i < page.Items.Count; i++)
            Assert.True(page.Items[i - 1].Total >= page.Items[i].Total);
    }

    [Fact]
    public async Task List_SortByTotalAscending_IsOrderedByTotal()
    {
        var page = await _client.GetFromJsonAsync<PagedResponse<OrderResponse>>(
            "/api/v1/orders?sort=total&pageSize=100");

        Assert.NotNull(page);
        Assert.True(page!.Items.Count >= 2);
        for (int i = 1; i < page.Items.Count; i++)
            Assert.True(page.Items[i - 1].Total <= page.Items[i].Total);
    }

    [Fact]
    public async Task List_UnknownSort_Returns400()
    {
        var response = await _client.GetAsync("/api/v1/orders?sort=bogus");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("sort", problem!.Errors.Keys);
    }

    [Fact]
    public async Task List_Search_IsAppliedByApi()
    {
        var create = await _client.PostAsJsonAsync("/api/v1/orders",
            new SaveOrderRequest("CUST-FINDME", [new SaveOrderLineRequest("P-1", "Мишка", 10m, 1)]));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        var page = await _client.GetFromJsonAsync<PagedResponse<OrderResponse>>("/api/v1/orders?search=FINDME");

        Assert.NotNull(page);
        Assert.Equal(1, page!.Total);
        Assert.Equal("CUST-FINDME", page.Items[0].CustomerId);
    }
}
