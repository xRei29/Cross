namespace Infrastructure.Persistence;

public sealed class OrderLineRow
{
    public int Id { get; set; }
    public string OrderId { get; set; } = "";   // зовнішній ключ
    public string ProductId { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int Quantity { get; set; }

    // Сторона "N" зв'язку 1:N
    public OrderRow Order { get; set; } = null!;
}
