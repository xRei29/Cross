using Contracts;
using System.ComponentModel.DataAnnotations;

namespace Web.Contracts;

// Модель форми. Атрибути дають миттєву перевірку для користувача,
// але остаточні правила (довжини, бізнес-логіка) перевіряє Api, тому тут їх навмисно менше.
public sealed class OrderEditModel
{
    [Required(ErrorMessage = "Ідентифікатор клієнта обов'язковий.")]
    public string CustomerId { get; set; } = "";

    public List<OrderLineEditModel> Lines { get; set; } = [new OrderLineEditModel()];

    public decimal Total => Lines.Sum(l => l.Price * l.Quantity);

    public SaveOrderRequest ToRequest() => new(
        CustomerId.Trim(),
        Lines.Select(l => new SaveOrderLineRequest(l.ProductId.Trim(), l.Name.Trim(), l.Price, l.Quantity))
             .ToList());

    public static OrderEditModel From(OrderResponse order) => new()
    {
        CustomerId = order.CustomerId,
        Lines = order.Lines
            .Select(l => new OrderLineEditModel
            {
                ProductId = l.ProductId,
                Name = l.Name,
                Price = l.Price,
                Quantity = l.Quantity
            })
            .ToList()
    };
}

public sealed class OrderLineEditModel
{
    [Required(ErrorMessage = "Артикул товару обов'язковий.")]
    public string ProductId { get; set; } = "";

    [Required(ErrorMessage = "Назва товару обов'язкова.")]
    public string Name { get; set; } = "";

    [Range(0d, 1_000_000_000d, ErrorMessage = "Ціна не може бути від'ємною.")]
    public decimal Price { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Кількість має бути більшою за нуль.")]
    public int Quantity { get; set; } = 1;
}
