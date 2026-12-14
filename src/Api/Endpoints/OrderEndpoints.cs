using System.Security.Cryptography;
using Api.Contracts;
using Api.Filters;
using Contracts;
using Core;
using Core.Abstractions;
using Core.Configuration;
using Core.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Api.Endpoints;

public static class OrderEndpoints
{
    // Поля, за якими Api вміє сортувати список (параметр sort)
    private static readonly string[] SortFields = ["id", "customerId", "createdAt", "total", "status"];

    public static void MapOrders(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/orders").WithTags("Orders");

        // GET список: пагінація, пошук і сортування на боці Api -> { items, total, page, pageSize }
        group.MapGet("/", Results<Ok<PagedResponse<OrderResponse>>, ValidationProblem>
            (IOrderStore store, int? page, int? pageSize, string? search, string? sort, bool? desc) =>
        {
            int pageNumber = page ?? 1;
            int size = pageSize ?? 20;
            string sortField = string.IsNullOrWhiteSpace(sort) ? "createdAt" : sort.Trim();

            var errors = new Dictionary<string, string[]>();
            if (pageNumber < 1) errors["page"] = ["Сторінка має бути не меншою за 1."];
            if (size is < 1 or > 100) errors["pageSize"] = ["Розмір сторінки — від 1 до 100."];
            if (!SortFields.Any(f => string.Equals(f, sortField, StringComparison.OrdinalIgnoreCase)))
                errors["sort"] = [$"Невідоме поле сортування. Дозволені: {string.Join(", ", SortFields)}."];
            if (errors.Count > 0) return TypedResults.ValidationProblem(errors);

            IEnumerable<Order> query = store.List();
            if (!string.IsNullOrWhiteSpace(search))
            {
                string term = search.Trim();
                query = query.Where(o =>
                    o.Id.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    o.CustomerId.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            List<Order> filtered = ApplySort(query, sortField, desc ?? false).ToList();
            List<OrderResponse> items = filtered
                .Skip((pageNumber - 1) * size)
                .Take(size)
                .Select(o => o.ToResponse())
                .ToList();

            return TypedResults.Ok(new PagedResponse<OrderResponse>(items, filtered.Count, pageNumber, size));
        });

        // GET за id
        group.MapGet("/{id}", Results<Ok<OrderResponse>, ProblemHttpResult> (string id, IOrderStore store) =>
            store.GetById(id) is { } found
                ? TypedResults.Ok(found.ToResponse())
                : OrderNotFound(id))
            .ProducesProblem(StatusCodes.Status404NotFound);

        // GET сума замовлення (маршрут варіанту)
        group.MapGet("/{id}/total", Results<Ok<OrderTotalResponse>, ProblemHttpResult>
            (string id, IOrderStore store, IOptions<OrdersOptions> options) =>
            store.GetById(id) is { } found
                ? TypedResults.Ok(new OrderTotalResponse(found.Id, found.Total, options.Value.Currency))
                : OrderNotFound(id))
            .ProducesProblem(StatusCodes.Status404NotFound);

        // POST: валідація робиться фільтром (до обробника)
        group.MapPost("/", Results<Created<OrderResponse>, ValidationProblem>
            (SaveOrderRequest request, IOrderStore store) =>
        {
            string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
            Order created = BuildOrder(id, request, createdAt: null);

            store.Add(created);
            return TypedResults.Created($"/api/v1/orders/{created.Id}", created.ToResponse());
        })
        .AddEndpointFilter<ValidationFilter<SaveOrderRequest>>();

        // PUT повністю замінює замовлення; змінювати можна лише Draft (інакше 409 від обробника винятків)
        group.MapPut("/{id}", Results<Ok<OrderResponse>, ProblemHttpResult, ValidationProblem>
            (string id, SaveOrderRequest request, IOrderStore store) =>
        {
            if (store.GetById(id) is not { } existing)
                return OrderNotFound(id);

            if (existing.Status != OrderStatus.Draft)
                throw new DomainException(
                    $"Замовлення {existing.Id} у статусі {existing.Status}, змінювати його не можна.");

            Order replacement = BuildOrder(existing.Id, request, existing.CreatedAt);
            store.Update(replacement);
            return TypedResults.Ok(replacement.ToResponse());
        })
        .AddEndpointFilter<ValidationFilter<SaveOrderRequest>>()
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        // DELETE
        group.MapDelete("/{id}", Results<NoContent, ProblemHttpResult> (string id, IOrderStore store) =>
            store.Remove(id) ? TypedResults.NoContent() : OrderNotFound(id))
            .ProducesProblem(StatusCodes.Status404NotFound);

        // Підтвердження замовлення; повторне або недозволене -> DomainException -> 409
        group.MapPost("/{id}/confirm", Results<Ok<OrderResponse>, ProblemHttpResult> (string id, IOrderStore store) =>
        {
            if (store.GetById(id) is not { } order)
                return OrderNotFound(id);

            order.Confirm();
            store.Update(order);
            return TypedResults.Ok(order.ToResponse());
        })
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);
    }

    // Єдиний формат 404: application/problem+json з title і detail (так само, як 400 і 409)
    private static ProblemHttpResult OrderNotFound(string id) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Замовлення не знайдено",
            detail: $"Замовлення з id {id} не існує.");

    // Сортування за полем sort і напрямком desc; за однакового ключа порядок стабілізує Id
    private static IEnumerable<Order> ApplySort(IEnumerable<Order> source, string field, bool descending)
    {
        Func<Order, object> key = field.ToLowerInvariant() switch
        {
            "id" => o => o.Id,
            "customerid" => o => o.CustomerId,
            "total" => o => o.Total,
            "status" => o => o.Status.ToString(),
            _ => o => o.CreatedAt
        };

        return descending
            ? source.OrderByDescending(key).ThenByDescending(o => o.Id)
            : source.OrderBy(key).ThenBy(o => o.Id);
    }

    // Валідний запит гарантовано проходить інваріанти домену, тому тут без додаткових перевірок.
    private static Order BuildOrder(string id, SaveOrderRequest request, DateTimeOffset? createdAt)
    {
        Order order = Order.Create(id, request.CustomerId, createdAt);
        foreach (SaveOrderLineRequest line in request.Lines)
            order.AddLine(line.ProductId, line.Name, line.Price, line.Quantity);

        return order;
    }
}
