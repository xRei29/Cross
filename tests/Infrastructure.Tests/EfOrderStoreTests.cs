using Core;
using Core.Domain;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Tests;

// Кожен тест отримує свою SQLite-базу в пам'яті зі схемою з міграції InitialCreate.
// Нові контексти над тим самим з'єднанням імітують "інший запит / перезапуск".
public sealed class EfOrderStoreTests : IDisposable
{
    private static readonly DateTimeOffset Created = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public EfOrderStoreTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.Migrate();
    }

    public void Dispose() => _connection.Dispose();

    private AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    private static Order MakeOrder(string id, params (string Product, decimal Price, int Qty)[] lines)
    {
        Order order = Order.Create(id, "CUST-001", Created);
        foreach (var (product, price, qty) in lines)
            order.AddLine(product, $"Товар {product}", price, qty);
        return order;
    }

    [Fact]
    public void Migration_IsApplied()
    {
        using var db = NewContext();

        Assert.Contains(db.Database.GetAppliedMigrations(), m => m.EndsWith("_InitialCreate", StringComparison.Ordinal));
        Assert.Empty(db.Database.GetPendingMigrations());
    }

    [Fact]
    public void Add_ThenRead_RestoresOrderInNewContext()
    {
        Order order = MakeOrder("ORD-T1", ("P-1", 100m, 2), ("P-2", 50.5m, 1));
        order.Confirm();
        using (var db = NewContext())
            new EfOrderStore(db).Add(order);

        using var db2 = NewContext();
        Order? loaded = new EfOrderStore(db2).GetById("ORD-T1");

        Assert.NotNull(loaded);
        Assert.Equal("CUST-001", loaded!.CustomerId);
        Assert.Equal(OrderStatus.Confirmed, loaded.Status);
        Assert.Equal(Created, loaded.CreatedAt);
        Assert.Equal(2, loaded.Lines.Count);
        Assert.Equal(250.5m, loaded.Total);
    }

    [Fact]
    public void GetById_IsCaseInsensitive()
    {
        using (var db = NewContext())
            new EfOrderStore(db).Add(MakeOrder("ORD-T1", ("P-1", 10m, 1)));

        using var db2 = NewContext();

        Assert.NotNull(new EfOrderStore(db2).GetById("ord-t1"));
    }

    [Fact]
    public void Add_DuplicateId_ThrowsDomainException()
    {
        using var db = NewContext();
        var store = new EfOrderStore(db);
        store.Add(MakeOrder("ORD-T1", ("P-1", 10m, 1)));

        var ex = Assert.Throws<DomainException>(() =>
            store.Add(MakeOrder("ord-t1", ("P-2", 20m, 1))));

        Assert.Contains("уже існує", ex.Message);
    }

    [Fact]
    public void Update_ReplacesLines()
    {
        using (var db = NewContext())
            new EfOrderStore(db).Add(MakeOrder("ORD-T1", ("P-1", 100m, 2), ("P-2", 50m, 1)));

        using (var db = NewContext())
            new EfOrderStore(db).Update(MakeOrder("ORD-T1", ("P-9", 10m, 3)));

        using var check = NewContext();
        Order loaded = new EfOrderStore(check).GetById("ORD-T1")!;

        Assert.Single(loaded.Lines);
        Assert.Equal("P-9", loaded.Lines[0].ProductId);
        Assert.Equal(30m, loaded.Total);
        Assert.Equal(1, check.OrderLines.Count());
    }

    [Fact]
    public void Remove_DeletesOrderAndItsLines()
    {
        using (var db = NewContext())
            new EfOrderStore(db).Add(MakeOrder("ORD-T1", ("P-1", 100m, 2), ("P-2", 50m, 1)));

        using (var db = NewContext())
            Assert.True(new EfOrderStore(db).Remove("ORD-T1"));

        using var check = NewContext();

        Assert.Null(new EfOrderStore(check).GetById("ORD-T1"));
        Assert.Equal(0, check.OrderLines.Count());
    }

    [Fact]
    public void Remove_UnknownId_ReturnsFalse()
    {
        using var db = NewContext();

        Assert.False(new EfOrderStore(db).Remove("NO-SUCH"));
    }

    [Fact]
    public void List_ReturnsAllOrdersSortedById()
    {
        using (var db = NewContext())
        {
            var store = new EfOrderStore(db);
            store.Add(MakeOrder("ORD-T3", ("P-1", 10m, 1)));
            store.Add(MakeOrder("ORD-T1", ("P-1", 10m, 1)));
            store.Add(MakeOrder("ORD-T2", ("P-1", 10m, 1)));
        }

        using var db2 = NewContext();
        var ids = new EfOrderStore(db2).List().Select(o => o.Id).ToList();

        Assert.Equal(["ORD-T1", "ORD-T2", "ORD-T3"], ids);
    }

    [Fact]
    public void Find_FiltersByPredicate()
    {
        using (var db = NewContext())
        {
            var store = new EfOrderStore(db);
            store.Add(MakeOrder("ORD-T1", ("P-1", 50m, 1)));
            store.Add(MakeOrder("ORD-T2", ("P-1", 50m, 3)));
            store.Add(MakeOrder("ORD-T3", ("P-1", 100m, 3)));
        }

        using var db2 = NewContext();
        var found = new EfOrderStore(db2).Find(o => o.Total > 100m);

        Assert.Equal(["ORD-T2", "ORD-T3"], found.Select(o => o.Id).Order().ToList());
    }
}
