namespace Web.Contracts;

// Результат операції запису: успіх або повідомлення + помилки полів (для 400)
public sealed record ApiResult(bool Ok, string? Message = null, Dictionary<string, string[]>? Errors = null);

// Тіло ProblemDetails / ValidationProblemDetails, яке повертає Api
public sealed record ProblemResponse(string? Title, string? Detail, Dictionary<string, string[]>? Errors);

// Параметри списку (пошук, сортування, сторінка); сервер їх обробляє
public sealed record OrdersQuery(
    string? Search = null,
    string? Sort = null,
    bool Desc = false,
    int Page = 1,
    int PageSize = 10);
