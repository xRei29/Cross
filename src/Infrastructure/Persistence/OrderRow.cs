using Core.Domain;

namespace Infrastructure.Persistence;

// Модель зберігання (не доменна сутність): публічні сетери й навігація потрібні ORM.
public sealed class OrderRow
{
    public string Id { get; set; } = "";
    public string CustomerId { get; set; } = "";
    public OrderStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Сторона "1" зв'язку 1:N
    public List<OrderLineRow> Lines { get; set; } = [];
}
