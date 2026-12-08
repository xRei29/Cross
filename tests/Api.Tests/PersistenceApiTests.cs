using Contracts;
using System.Net;
using System.Net.Http.Json;
using Api.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

public class PersistenceApiTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public PersistenceApiTests(ApiFactory factory)
    {
        _factory = factory;
    }

    // Фабрика для двох запусків поспіль із одним і тим самим файлом БД
    private sealed class SharedDbFactory : ApiFactory
    {
        public SharedDbFactory(string dbPath) : base(dbPath, ownsDatabase: false)
        {
        }
    }

    [Fact]
    public void Factory_UsesIsolatedTemporaryDatabase()
    {
        var configuration = _factory.Services.GetRequiredService<IConfiguration>();
        string? connectionString = configuration.GetConnectionString("AppDb");

        Assert.NotNull(connectionString);
        Assert.Contains("crossapp-test-", connectionString);
    }

    [Fact]
    public async Task Data_Survives_ApplicationRestart()
    {
        string dbPath = ApiFactory.NewTempDbPath();
        try
        {
            string id;

            // Перший "запуск": створюємо замовлення
            using (var first = new SharedDbFactory(dbPath))
            {
                var client = first.CreateClient();
                var request = new SaveOrderRequest("CUST-001", [new SaveOrderLineRequest("P-1", "Mouse", 100m, 2)]);
                var response = await client.PostAsJsonAsync("/api/orders", request);

                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
                var created = await response.Content.ReadFromJsonAsync<OrderResponse>();
                id = created!.Id;
            }

            // Другий "запуск": застосунок новий, а замовлення на місці
            using (var second = new SharedDbFactory(dbPath))
            {
                var client = second.CreateClient();
                var response = await client.GetAsync($"/api/orders/{id}");

                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var order = await response.Content.ReadFromJsonAsync<OrderResponse>();
                Assert.Equal(200m, order!.Total);
                Assert.Single(order.Lines);
            }
        }
        finally
        {
            ApiFactory.DeleteDatabase(dbPath);
        }
    }
}