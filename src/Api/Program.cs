using System.Text.Json;
using Api.Contracts;
using Api.Endpoints;
using Api.Infrastructure;
using Contracts;
using Core;
using Core.Abstractions;
using Core.Configuration;
using FluentValidation;
using Infrastructure;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();                       // формат помилок RFC 9457
// Єдиний стиль імен JSON задано явно (camelCase), а не покладаємося на значення за замовчуванням
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);
builder.Services.AddExceptionHandler<DomainExceptionHandler>();   // DomainException -> 409

// Некоректне тіло (кривий JSON, "quantity":"abc") -> 400 без винятку, а не 500
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);

// Ключ Orders:Currency з appsettings.json (той самий механізм, що в Lab 9)
builder.Services.Configure<OrdersOptions>(builder.Configuration.GetSection("Orders"));

// Валідатор не має стану, тому Singleton
builder.Services.AddSingleton<IValidator<SaveOrderRequest>, SaveOrderRequestValidator>();

// База даних: DbContext за замовчуванням Scoped (один на HTTP-запит), бо він не потокобезпечний.
// Рядок підключення береться з ConnectionStrings:AppDb у момент створення контексту.
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseSqlite(ResolveConnectionString(
        sp.GetRequiredService<IConfiguration>(),
        sp.GetRequiredService<IHostEnvironment>().ContentRootPath)));

// Сховище: Core знає лише інтерфейс IOrderStore, реалізація на EF підставляється тут
builder.Services.AddScoped<IOrderStore, EfOrderStore>();

// CORS: дозволяємо браузерному клієнту з origin Web (схема + хост + порт).
// Для Blazor Interactive Server він не потрібен (запит до Api робить сервер Web),
// але потрібен для WebAssembly або будь-якого іншого браузерного клієнта.
string webOrigin = builder.Configuration["Cors:WebOrigin"] ?? "http://localhost:5090";
builder.Services.AddCors(options => options.AddPolicy("web", policy => policy
    .WithOrigins(webOrigin)
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

// У Development застосовуємо міграції й, якщо база порожня, додаємо тестові замовлення.
// У Production схему оновлюють командою: dotnet ef database update
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    string database = db.Database.GetDbConnection().DataSource;
    LogDatabasePath(app.Logger, database);
    db.Database.Migrate();

    // Seed:DemoData=false вимикає демо-дані (потрібно, щоб показати порожній список)
    bool seedDemo = app.Configuration.GetValue("Seed:DemoData", true);
    if (seedDemo && !db.Orders.Any())
    {
        var store = scope.ServiceProvider.GetRequiredService<IOrderStore>();
        foreach (var order in SampleData.Orders())
            store.Add(order);
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseCors("web");   // до MapOrders(), щоб політика діяла на маршрути

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();               // /openapi/v1.json
    app.MapScalarApiReference();    // /scalar/v1

    // Лише для демонстрації: неочікуваний виняток дає 500 без стеку й деталей
    app.MapGet("/api/boom", () =>
    {
        throw new InvalidOperationException("секретна внутрішня деталь");
    });
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapOrders();

app.Run();

// Відносний шлях до файлу БД будуємо від каталогу застосунку (ContentRootPath), а не від cwd,
// і створюємо каталог, якщо його немає.
static string ResolveConnectionString(IConfiguration configuration, string contentRootPath)
{
    string raw = configuration.GetConnectionString("AppDb") ?? "Data Source=data/app.db";
    var csb = new SqliteConnectionStringBuilder(raw);

    if (!Path.IsPathRooted(csb.DataSource))
    {
        string full = Path.Combine(contentRootPath, csb.DataSource);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        csb.DataSource = full;
    }

    return csb.ConnectionString;
}

// Потрібно, щоб WebApplicationFactory<Program> бачив точку входу в інтеграційних тестах
public partial class Program
{
    // Згенерований метод логування: шаблон розбирається один раз, а не при кожному виклику
    [LoggerMessage(Level = LogLevel.Information, Message = "SQLite база: {Database}")]
    private static partial void LogDatabasePath(ILogger logger, string database);
}
