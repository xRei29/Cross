using Core;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

// Реалізація IOrderStore з Core на EF Core + SQLite.
// DbContext не потокобезпечний, тому сховище живе як Scoped (один екземпляр на HTTP-запит).
public sealed class EfOrderStore(AppDbContext db) : IOrderStore
{
    // Рядок БД -> доменне замовлення: лише через фабрику домену (Create, AddLine, Confirm/Cancel)
    private static Order ToDomain(OrderRow row) =>
        Order.FromDto(new OrderDto(
            row.Id,
            row.CustomerId,
            row.Status,
            row.Lines.OrderBy(l => l.Id)
                .Select(l => new OrderLineDto(l.ProductId, l.Name, l.Price, l.Quantity))
                .ToList(),
            row.CreatedAt));

    private static List<OrderLineRow> ToLineRows(Order order) =>
        order.Lines
            .Select(l => new OrderLineRow
            {
                ProductId = l.ProductId,
                Name = l.Name,
                Price = l.Price,
                Quantity = l.Quantity
            })
            .ToList();

    private static OrderRow ToRow(Order order) => new()
    {
        Id = order.Id,
        CustomerId = order.CustomerId,
        Status = order.Status,
        CreatedAt = order.CreatedAt,
        Lines = ToLineRows(order)
    };

    public IReadOnlyList<Order> List() =>
        db.Orders.AsNoTracking().Include(o => o.Lines)
            .OrderBy(o => o.Id)
            .AsEnumerable()            // далі LINQ to Objects: ToDomain не перекласти в SQL
            .Select(ToDomain)
            .ToList();

    public Order? GetById(string id) =>
        db.Orders.AsNoTracking().Include(o => o.Lines).SingleOrDefault(o => o.Id == id) is { } row
            ? ToDomain(row)
            : null;

    public void Add(Order item)
    {
        ArgumentNullException.ThrowIfNull(item);

        // Повторний id -> керована помилка (DomainException -> 409), а не 500 з UNIQUE
        if (db.Orders.Any(o => o.Id == item.Id))
            throw new DomainException($"Замовлення з id={item.Id} уже існує.");

        db.Orders.Add(ToRow(item));
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            // 19 = порушення обмеження (гонка двох запитів з однаковим id)
            throw new DomainException($"Замовлення з id={item.Id} уже існує.", ex);
        }
    }

    public void Update(Order item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var row = db.Orders.Include(o => o.Lines).Single(o => o.Id == item.Id);
        row.CustomerId = item.CustomerId;
        row.Status = item.Status;
        row.CreatedAt = item.CreatedAt;

        // Рядки замовлення замінюємо повністю: старі видаляємо, нові додаємо
        db.OrderLines.RemoveRange(row.Lines.ToList());
        foreach (OrderLineRow line in ToLineRows(item))
        {
            line.OrderId = row.Id;
            db.OrderLines.Add(line);
        }

        db.SaveChanges();
    }

    public bool Remove(string id)
    {
        var row = db.Orders.Include(o => o.Lines).SingleOrDefault(o => o.Id == id);
        if (row is null) return false;

        db.Orders.Remove(row);         // рядки видаляються каскадно
        db.SaveChanges();
        return true;
    }

    // Func<Order,bool> не можна перекласти в SQL, тому фільтруємо вже доменні об'єкти в пам'яті
    public IReadOnlyList<Order> Find(Func<Order, bool> predicate) =>
        List().Where(predicate).ToList();
}