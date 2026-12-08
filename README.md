# CrossApp
Наскрізний проєкт з крос-платформного програмування.

Предметна область: Замовлення.
Сутності: Customer (клієнт), Product (товар), Order (замовлення), OrderLine (рядок замовлення).
Призначення: оформлення замовлень клієнтами та підрахунок сум.

## Структура проєкту
- src/Core — class library, спільна логіка (наразі: збір інформації про середовище виконання). Не має точки входу, не запускається самостійно.
- src/Cli — консольний застосунок, використовує Core через ProjectReference, лише форматує вивід.

Заплановані каталоги в Core (наступні тижні):
- Core/Dto/ — record-типи форматів даних (тиждень 3)
- Core/Domain/ — сутності з поведінкою (тиждень 4)
- Core/Storage/ — реалізації сховищ (тиждень 5)

## Середовище розробки
- ОС: Windows 10 (build 10.0.26200)
- .NET SDK: 8.0.30
- Редактор: VS Code + C# Dev Kit
- RID: win-x64

## Запуск

    dotnet build
    dotnet run --project src/Cli

Запуск у JSON-режимі:

    dotnet run --project src/Cli -- --json

## Multi-targeting (Core)

Core.csproj зібрано під два TFM (TargetFrameworks): net8.0 та net9.0.

    dotnet build src/Core/Core.csproj

У Core/EnvironmentInfo.cs додано умовну компіляцію (#if NET9_0_OR_GREATER), яка визначає поле BuildNote залежно від TFM, під яким зібрано Core. При запуску Cli (зібраного під net8.0) виводиться:

    Нотатка збірки  : збірка під net8.0

## Публікація

    dotnet publish src/Cli -c Release -r win-x64 --self-contained true -o publish/win-x64-sc
    dotnet publish src/Cli -c Release -r win-x64 --self-contained false -o publish/win-x64-fd
    dotnet publish src/Cli -c Release -r linux-x64 --self-contained true -o publish/linux-x64-sc

| RID | Режим | Розмір | Runtime потрібен |
|---|---|---|---|
| win-x64 | self-contained | 70.54 MB | ні |
| win-x64 | framework-dependent | 0.17 MB | так (.NET 8) |
| linux-x64 | self-contained | ~70 MB | ні |

Self-contained включає весь .NET runtime, тому не потребує встановленого .NET на цільовій машині — ціна: розмір у ~400 разів більший за framework-dependent.

Запуск self-contained напряму (без dotnet run, працює на будь-якому Windows x64, навіть без встановленого .NET):

    .\publish\win-x64-sc\Cli.exe

Запуск framework-dependent (потребує встановленого .NET 8 на машині, де запускається):

    .\publish\win-x64-fd\Cli.exe

## Перевірка linux-x64 через Docker

Оскільки фізична машина — Windows, для реального запуску Linux-бінарника використано контейнер з мінімальним образом (лише системні залежності, без встановленого .NET runtime — бо публікація self-contained):

    docker run --rm -v "${PWD}\publish\linux-x64-sc:/app" mcr.microsoft.com/dotnet/runtime-deps:8.0 /app/Cli

Вивід підтвердив коректний запуск:

    ОС              : Debian GNU/Linux 12 (bookworm)
    RID (визначено) : linux-x64
    Каталог         : /app/

## Додаткові завдання

### PublishSingleFile

    dotnet publish src/Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish/win-x64-singlefile

Кількість файлів: 3 (замість ~187 у звичайній self-contained публікації). Розмір: 64.44 MB. Застосунок запускається і працює коректно.

### PublishTrimmed

    dotnet publish src/Cli -c Release -r win-x64 --self-contained true -p:PublishTrimmed=true -o publish/win-x64-trimmed

Розмір: 18.11 MB (менше за звичайний self-contained у ~4 рази). Збірка видала 2 попередження IL2026 про JsonSerializer.Serialize — trimming-аналізатор попереджає, що серіалізація через рефлексію може непередбачувано зламатися після видалення "невикористаного" коду, оскільки лінкер не завжди здатний статично визначити, які типи насправді потрібні для JSON-серіалізації. У цьому проєкті застосунок все одно запустився коректно, але для складнішого коду з динамічними типами trimming міг би призвести до помилки під час виконання.

### Умовна компіляція (multi-targeting)

У Core/EnvironmentInfo.cs додано директиви #if #if NET9_0_OR_GREATER, які визначають поле BuildNote залежно від TFM (див. розділ "Multi-targeting" вище).

### Перевірка публікації іншої ОС у Docker

Виконано публікацію під linux-x64 і перевірку реальним запуском у Docker-контейнері (див. розділ "Перевірка linux-x64 через Docker" вище).



## Лабораторна 3: DTO та імпорт CSV/JSON

### Record-типи (Core/Dto)
- ProductDto(Id, Name, Price, Note?) — Note nullable, бо примітка необов'язкова
- CustomerDto(Id, Name, Email?) — Email nullable, бо клієнт може його не вказати

### Формат файлу
- data/sample.csv — роздільник `;`, є рядок заголовка (id;name;price), кодування UTF-8
- data/sample.json — масив об'єктів ProductDto
- data/mixed.csv — розпізнавання за префіксом (P — товар, C — клієнт)

Файл sample.csv навмисно містить 3 пошкоджені рядки (порожня ціна, порожня назва, забагато колонок) — тестові дані для перевірки обробки помилок.

### Запуск

    dotnet run --project src/Cli
    dotnet run --project src/Cli -- data/sample.json
    dotnet run --project src/Cli -- data/mixed.csv
    dotnet run --project src/Cli -- data/nonexistent.csv

### Вивід (коректний файл)

    Завантажено записів: 10
      PR-001   Ноутбук Lenovo IdeaPad           24999.99
      PR-002   Миша бездротова Logitech           399.50
      PR-003   Клавіатура механічна              1899.00
      PR-004   Монітor 27 дюймів                 8500.00
      PR-005   Навушники накладні                1250.75
    Пропущено рядків: 3
      ! рядок 12: ціна '' не є коректним невід'ємним числом
      ! рядок 13: назва порожня
      ! рядок 14: занадто багато колонок: 4
    Всього: 13, прийнято: 10, пропущено: 3, помилок: 23.1%

### Патерни у switch expression (ProductCsvImporter.ParseLine)
- Патерн властивості: `{ Length: < 3 }` — перевірка кількості колонок
- Патерн списку: `[_, "", _]` — порожня назва
- Патерн з умовою (when): перевірка коректності ціни через TryParse
- Патерн списку зі змінними: `[var id, var name, var price]` — успішний розбір
- Wildcard `_` — забагато колонок

### Додаткові завдання
- JSON-імпортер (ProductJsonImporter) — вибір за розширенням файлу через switch
- MixedImporter — розпізнавання різнорідних рядків за префіксом (P/C), повертає ImportResult<object>
- Статистика імпорту (всього/прийнято/пропущено/% помилок) одним рядком


## Лабораторна 4: Доменна модель (Order/OrderLine)

### Сутності (Core/Domain)
- Order(Id, CustomerId, Status, Lines) — агрегат, приватний конструктор, фабричний метод Create
- OrderLine(ProductId, Name, Price, Quantity) — рядок замовлення
- OrderStatus (enum) — Draft, Confirmed, Cancelled
- CatalogProduct — доменна обгортка над ProductDto (тиждень 3)

### Інваріанти

| Правило | Виняток | Метод |
|---|---|---|
| Id / CustomerId не порожні | ArgumentException | Order.Create |
| Ціна не від'ємна | ArgumentOutOfRangeException | Order.AddLine |
| Кількість > 0 | ArgumentOutOfRangeException | Order.AddLine |
| Рядки лише в статусі Draft | InvalidOperationException | Order.AddLine |
| Не підтвердити порожнє замовлення | InvalidOperationException | Order.Confirm |
| Дозволені лише певні переходи статусу | InvalidOperationException | Order.ChangeStatus |

### Запуск

    dotnet run --project src/Cli

### Вивід

    === Сценарій 1: успіх ===
    Замовлення ORD-001 (клієнт CUST-001) — 2 поз., сума 25798.99, статус: Draft
    Замовлення ORD-001 (клієнт CUST-001) — 2 поз., сума 25798.99, статус: Confirmed

    === Сценарій 2: порушення інваріантів ===
      додавання рядка до підтвердженого замовлення: InvalidOperationException — ...
      від'ємна ціна: ArgumentOutOfRangeException — ...
      нульова кількість: ArgumentOutOfRangeException — ...
      підтвердження порожнього замовлення: InvalidOperationException — ...
      повторне підтвердження: InvalidOperationException — ...
      скасування вже скасованого замовлення: InvalidOperationException — ...

### DTO vs сутність
DTO (ProductDto, OrderDto) — незмінний формат даних, без перевірок. Сутність (Order, CatalogProduct) — власник бізнес-правил, гарантує коректний стан. Зв'язок — ToDto/FromDto.

### Додаткові завдання
- CatalogProductBuilder — ImportResult<ProductDto> → ImportResult<CatalogProduct>, об'єднує помилки парсингу й доменних перевірок
- OrderPolicy — інваріант на кілька замовлень клієнта, винесений окремо від Order (потребує доступу до інших замовлень — це прийде зі сховищем на тижні 5)
- OrderStatus як enum з перевіркою дозволених переходів через switch expression у ChangeStatus


## Лабораторна робота 5 — Сервісний шар: інтерфейси, два сховища, ручний DI

### Що додано
- `Core/Abstractions/IOrderStore.cs` — контракт сховища (List, GetById, Add, Update, Remove, Find)
- `Core/Storage/InMemoryOrderStore.cs` — реалізація на Dictionary (дані живуть, поки працює процес)
- `Core/Storage/FileOrderStore.cs` — реалізація на JSON-файлі (дані зберігаються між запусками через OrderDto)
- `Core/Storage/CachingOrderStore.cs` — декоратор, що кешує список замовлень поверх будь-якого іншого IOrderStore
- `Cli/StoreFactory.cs` — вибір конкретної реалізації за аргументами командного рядка
- `Core/Services/OrderService.cs` — сервіс, що працює лише через IOrderStore (CreateOrder, AddLine, Confirm, All, Find)
- `Core/SampleData.cs` — 15 демозаписів для InMemory-режиму
- Composition root переміщено в `Cli/Program.cs`: тільки там створюються конкретні класи сховищ

### Запуск

| Команда | Сховище | Поведінка |
|---|---|---|
| `dotnet run --project src/Cli` | InMemoryOrderStore | Дані скидаються при кожному запуску |
| `dotnet run --project src/Cli -- --file` | FileOrderStore | Дані накопичуються в `data/orders.json` |
| `dotnet run --project src/Cli -- --cache` | CachingOrderStore (поверх InMemory) | Кешує список замовлень |
| `dotnet run --project src/Cli -- --file --cache` | CachingOrderStore (поверх File) | Файл + кеш одночасно |

### Ключова ідея
`OrderService` приймає в конструкторі тип `IOrderStore`, а не конкретний клас — тому його можна використовувати з будь-якою реалізацією сховища без змін у самому сервісі. Вибір конкретної реалізації відбувається один раз, у `StoreFactory`, яку викликає `Program.cs`.

### Перевірено
- Два запуски з `--file` поспіль дають накопичення записів у `data/orders.json` (не перезапис)
- Пошук `"FileOrderStore"` у `src/Core` знаходиться лише у файлі самої реалізації
- Пошук `"Console."` у `src/Core` — 0 результатів
- Сценарій відмови: дублікат id та AddLine до неіснуючого замовлення коректно кидають `InvalidOperationException` з читабельним повідомленням

## Лабораторна робота 6 — Доменні події, делегати Action/Func, лямбди

### Що додано
- `Core/Events/OrderChangeKind.cs` — enum видів зміни (Created, LineAdded, Confirmed)
- `Core/Events/OrderChangedEventArgs.cs` — дані події: OrderId, Kind, LinesCount, Total, At
- `Core/Services/OrderService.cs` — подія `event EventHandler<OrderChangedEventArgs>? Changed`, приватний метод `OnChanged`, виклик після кожної успішної зміни (CreateOrder, AddLine, Confirm)
- `Core/Import/ProductCsvImporter.cs` — додатковий параметр `Action<string>? onSkippedLine` для звіту про пропущені рядки CSV
- `Cli/Program.cs` — два підписники на подію: локальний метод `OnOrderChanged` (консоль + `logs/app.log`) і лямбда-лічильник `(_, _) => changes++`; показано `-=` і сценарій відмови

### Запуск
| Команда | Що перевіряє |
|---|---|
| `dotnet run --project src/Cli` | подія працює з InMemoryOrderStore |
| `dotnet run --project src/Cli -- --file` | подія працює з FileOrderStore |

Лог подій: `src/Cli/bin/Debug/net8.0/logs/app.log` (створюється автоматично).

### Ключова ідея
`OrderService` не знає про консоль чи файл — він лише піднімає подію `Changed` після успішної зміни стану. Хто і як реагує на подію, вирішує `Program.cs`. Подія не піднімається, якщо операція впала на інваріанті (виняток кидається раніше, ніж викликається `OnChanged`).

### Перевірено
- Пошук `"Console"` і `"logs"` у `src/Core` — 0 результатів
- Кожна успішна операція дає рівно одне повідомлення в консолі й файлі
- Операція, що впала на інваріанті (AddLine до неіснуючого замовлення, Confirm порожнього замовлення) — повідомлення немає
- Після `service.Changed -= OnOrderChanged` консоль і файл мовчать, але лямбда-лічильник продовжує рахувати
- `logs/app.log` формується через `Path.Combine` + `Directory.CreateDirectory`

## Лабораторна робота 7 — LINQ to Objects, звіти

Додано `Core/Reports/ReportService.cs` — 4 звіти через `IEnumerable<Order>` → `IReadOnlyList<DTO>`:
топ-5 клієнтів за сумою (`GroupBy`+`Select`+`OrderByDescending`+`ThenBy`), замовлення дорожче N
(`Where`+`OrderByDescending`), групування за статусом (`GroupBy`), агрегати суми/середнього/максимуму
(`Sum`/`Average`/`Max` з перевіркою на порожнє джерело). `Program.cs` викликає підкоманди
`report-top | report-expensive | report-status | report-sum` і лише виводить готові DTO.

Демонстрація відкладеного виконання: запит `source.Where(...)` будується, але не виконується,
поки його не перебрати. `Count()` до і після зміни джерела дав різні числа (13 → 14), а після
`ToList()` результат "заморожується" у знімку і більше не змінюється (14), навіть якщо джерело
потім очистити.

**Порівняння:**

- **Query syntax** читається зверху вниз як "взяти → згрупувати → відсортувати → вибрати", схоже на SQL. Зручний, коли запит складний: кілька джерел, `join`, `let`.
- **Методний синтаксис** коротший і звичніший для простих ланцюжків. Для цього звіту він компактніший, тому основним я залишив його.
- **Результат однаковий:** і `report-status`, і блок "Query syntax" виводять Draft 12/6767,50, Confirmed 6/3759,98, Cancelled 1/177,50.

**Додаткові завдання:**
- `GroupJoin` клієнтів (`CustomerDto`) і замовлень — на відміну від `Join`, зберігає клієнтів
  без жодного замовлення (з порожньою групою), а не відкидає їх.
- Власний generic extension-метод `TopBy<T, TKey>` (`OrderByDescending`+`Take`), застосований
  у двох різних звітах — з ключем `decimal` (сума) і з ключем `int` (кількість замовлень).
- `ByStatusQuerySyntax` — той самий звіт по статусах через query syntax (`from...group...into...select`),
  вивід ідентичний методному синтаксису `ByStatus`.
- `--bench`: `Stopwatch`-порівняння на 100 000 згенерованих замовлень — варіант з проміжним
  `ToList()` у середині ланцюжка проти варіанту без нього.



  ## Лабораторна робота 8 — async/await, скасування, доменні винятки, unit-тести

Імпорт замовлень з JSON став асинхронним: `IOrderImporter.ImportAsync` → `JsonOrderImporter`
(`FileStream` з `useAsync: true`, `JsonSerializer.DeserializeAsync`) → `OrderService.ImportAsync` → Cli.
`CancellationToken` створює `Program` і передає всім рівням; повторний імпорт ідемпотентний
(замовлення з наявним id пропускаються). Помилки розділені: бізнес-правила — `DomainException`,
некоректні аргументи — `ArgumentException`, технічні збої файлу — `StorageException` з `InnerException`.

### Запуск
| Команда | Що перевіряє |
|---|---|
| `dotnet test` | 32 unit-тести Core (без консолі й диска) |
| `dotnet run --project src/Cli -- import data/orders-import.json` | успішний імпорт |
| `... import data/orders-import.json --cancel-after=300` | скасування: «Імпорт скасовано.» |
| `... import data/orders-import.json --timeout=300` | таймаут (окремо від скасування користувачем) |
| `... import-stream data/orders-import.json --slow` | потокове читання (`IAsyncEnumerable`) |
| `... import data/orders-bad.json` | «Дані відхилено: Запис 2: ...» |
| `... import data/orders-broken.json` | `StorageException` з `JsonException` |

Ctrl+C під час `import ... --slow` також скасовує імпорт.

### Перевірено
- `dotnet test` двічі: 32 з 32 пройшли
- Скасований токен + неіснуючий файл дає скасування, а не `FileNotFoundException`
- Повторний імпорт у `--file`: 5 додано, потім 0 додано і 5 пропущено
- Пошук `.Result`, `.Wait()`, `async void` у `src/Core` і `src/Cli` — 0 результатів

### Додаткові завдання
- `StreamAsync` + `await foreach` + `[EnumeratorCancellation]`
- `CreateLinkedTokenSource`: таймаут відрізняється від скасування користувачем
- `IProgress<int>` (синхронна реалізація `ConsoleProgress`)
- Покриття (coverlet): рядки 40,94%, гілки 35,32% по всьому `Core`


## Лабораторна 9. Конфігурація, шляхи та JSON

Налаштування винесені з коду в `src/Cli/appsettings*.json`. Секрети в репозиторії не зберігаються.

### Джерела конфігурації (від слабшого до сильнішого)

1. `appsettings.json`
2. `appsettings.{профіль}.json` (профіль береться зі змінної `CROSSAPP_ENVIRONMENT`, за замовчуванням `Development`)
3. user-secrets
4. змінні середовища з префіксом `CROSSAPP_`
5. аргументи командного рядка

Пізніше джерело перекриває раніше.

### Ключі

| Ключ | Значення за замовчуванням | Змінна середовища | Призначення |
|---|---|---|---|
| `Storage:DataPath` | `data` | `CROSSAPP_Storage__DataPath` або `CROSSAPP_DATA_PATH` | каталог даних (відносний рахується від `AppContext.BaseDirectory`) |
| `Storage:FileName` | `orders.json` | `CROSSAPP_Storage__FileName` | ім'я файлу даних |
| `Logging:MinimumLevel` | `Information` | `CROSSAPP_Logging__MinimumLevel` | мінімальний рівень логу |
| `Orders:Currency` | `UAH` | `CROSSAPP_Orders__Currency` | валюта замовлень (ключ варіанту) |
| `EnvironmentName` | `Development` | `CROSSAPP_EnvironmentName` | назва профілю |
| `Integration:ApiKey` | немає | `CROSSAPP_Integration__ApiKey` | секрет, лише user-secrets або змінна |

Вкладений ключ у змінній середовища записується через `__`.

### Профілі

- **Development:** рівень логу `Debug`, дані в `data`.
- **Production:** рівень логу `Warning`, дані в `data-prod`.

### Секрети

```powershell
dotnet user-secrets init --project src/Cli
dotnet user-secrets set "Integration:ApiKey" "<ключ>" --project src/Cli
dotnet user-secrets list --project src/Cli
```

У Windows: `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`. Файл не зашифрований, тому не для продакшену. Програма друкує лише довжину ключа.

### Запуск

```powershell
dotnet run --project src/Cli -- config
dotnet run --project src/Cli -- export
dotnet run --project src/Cli -- list

$env:CROSSAPP_DATA_PATH = "$env:TEMP\crossapp-data"
dotnet run --no-build --project src/Cli -- export

$env:CROSSAPP_ENVIRONMENT = "Production"
dotnet run --no-build --project src/Cli -- config
```

```bash
CROSSAPP_DATA_PATH=/tmp/crossapp-data dotnet run --project src/Cli -- export
CROSSAPP_ENVIRONMENT=Production dotnet run --project src/Cli -- config
```

### Запис JSON

`FileOrderStore` пише атомарно: спершу в `orders.json.tmp`, потім `File.Move(..., overwrite: true)`. Ключі camelCase, кирилиця не екранується (`UnsafeRelaxedJsonEscaping`). Пошкоджений файл дає `StorageException` з `JsonException` усередині, а `export` його відновлює.

### Команди демонстрації
```
dotnet run --no-build --project src/Cli -- config
cd src\Cli
dotnet run --no-build -- config
cd ..\..
```
```
dotnet run --no-build --project src/Cli -- export
$env:CROSSAPP_DATA_PATH = "$env:TEMP\crossapp-data"
dotnet run --no-build --project src/Cli -- export
explorer "$env:TEMP\crossapp-data"
Remove-Item Env:CROSSAPP_DATA_PATH
```
```

dotnet user-secrets list --project src/Cli
```

## Лабораторна 10. Minimal API для замовлень

Проєкт `src/Api` (net10.0) — HTTP-обгортка над `Core`: CRUD, валідація (FluentValidation), помилки у форматі ProblemDetails, OpenAPI та Scalar (лише в Development).

### Запуск

```powershell
dotnet run --project src/Api --urls http://localhost:5080
```

- Scalar UI: http://localhost:5080/scalar/v1
- OpenAPI: http://localhost:5080/openapi/v1.json
- Health: http://localhost:5080/health

### Маршрути

| Метод | Шлях | Тіло | Коди |
|---|---|---|---|
| GET | `/api/orders?page&pageSize&search` | — | 200, 400 |
| GET | `/api/orders/{id}` | — | 200, 404 |
| GET | `/api/orders/{id}/total` | — | 200, 404 |
| POST | `/api/orders` | `SaveOrderRequest` | 201 (+Location), 400 |
| PUT | `/api/orders/{id}` | `SaveOrderRequest` | 200, 400, 404, 409 |
| DELETE | `/api/orders/{id}` | — | 204, 404 |
| POST | `/api/orders/{id}/confirm` | — | 200, 404, 409 |

### Приклади curl (PowerShell: `curl.exe`)

```powershell
$OutputEncoding = [System.Text.UTF8Encoding]::new()
'{"customerId":"CUST-001","lines":[{"productId":"P-1","name":"Мишка","price":100,"quantity":2}]}' | curl.exe -i -X POST http://localhost:5080/api/orders -H "Content-Type: application/json; charset=utf-8" --data-binary "@-"
curl.exe -i http://localhost:5080/api/orders/ORD-001/total
curl.exe -i -X DELETE http://localhost:5080/api/orders/<id>
```

### Помилки

Відповіді 400/404/409/500 мають формат `application/problem+json`. Доменні порушення дають 409, а внутрішні винятки — 500 без деталей.

### DI

`IOrderStore` зареєстровано як Singleton (`LockedOrderStore` над `InMemoryOrderStore`, доступ під `lock`).

### Тести

```powershell
dotnet test
```

Core.Tests — 56, Api.Tests — 14.



## Лабораторна 11. EF Core і SQLite

Сховище замовлень перенесено з пам'яті в SQLite через EF Core. HTTP-маршрути та DTO не змінились.

### Структура

- `Core` не знає про EF (немає пакетів EF, залишився `IOrderStore`).
- `Infrastructure` містить `AppDbContext`, `OrderRow`, `OrderLineRow`, `EfOrderStore` і міграції.
- `Api` реєструє `AppDbContext` і `IOrderStore` як Scoped.

### Рядок підключення

`ConnectionStrings:AppDb` в `appsettings.json` (за замовчуванням `Data Source=data/app.db`). Відносний шлях рахується від `src/Api`. Інший файл можна задати змінною середовища `ConnectionStrings__AppDb`.

### Міграції

```powershell
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate --project src/Infrastructure --startup-project src/Api --output-dir Migrations
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

Міграції лежать у git. Файл бази (`*.db`, `*.db-wal`, `*.db-shm`) у `.gitignore`.

### Скинути базу

```powershell
Remove-Item src/Api/data/app.db*
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```

У режимі Development застосунок сам застосовує міграції (`Migrate()`) і заповнює порожню таблицю демо-даними.

### Тести

```powershell
dotnet test
```

Core.Tests — 56, Api.Tests — 16 (на тимчасовій БД), Infrastructure.Tests — 9 (SQLite в пам'яті). Разом 81.




## Лабораторна 12. Blazor-клієнт до Api

Проєкт `src/Web` (net10.0): другий клієнт того самого Api (перший: консольний Cli). Web не посилається на `Infrastructure`, не має рядка підключення до бази і не дублює бізнес-логіку: усе робить Api.

### Де виконується код

Обрано **Blazor Web App, режим Interactive Server** (`@rendermode InteractiveServer`). Код компонентів виконується на сервері Web, а в браузер по SignalR надходять лише оновлення інтерфейсу. Запит до Api робить сервер Web (HTTP між серверами), тому браузерний CORS до нього не застосовується. Політику CORS в Api все одно налаштовано для WebAssembly або іншого браузерного клієнта.

### Структура

- `src/Web`: `Program.cs`, `appsettings.json` (`Api:BaseUrl`), `Contracts/` (моделі форми, `ApiResult`), `Services/OrdersApiClient.cs`, `Components/Pages/` (`Orders.razor`, `OrderEdit.razor`).
- `src/Contracts`: спільні DTO запитів і відповідей (`OrderResponse`, `PagedResponse`, `SaveOrderRequest`), на які посилаються Api і Web.

### Запуск (два процеси)

```powershell
# Термінал 1
dotnet run --project src/Api --urls http://localhost:5080
# Термінал 2
dotnet run --project src/Web --urls http://localhost:5090
```

- Api: http://localhost:5080 (Scalar: `/scalar/v1`)
- Web: http://localhost:5090/orders

### Ключі конфігурації

| Ключ | Де | Значення за замовчуванням |
|---|---|---|
| `Api:BaseUrl` | `src/Web/appsettings.json` | `http://localhost:5080` |
| `Cors:WebOrigin` | `src/Api/appsettings.json` | `http://localhost:5090` |
| `Seed:DemoData` | Api (змінна `Seed__DemoData`) | `true`; `false` вимикає демо-дані |

Адреси Api в `.razor` і `.cs` файлах Web немає, лише в конфігурації.

### Можливості

- Список замовлень: таблиця, стан завантаження, текст для порожнього списку, пошук, сортування і сторінки (виконує Api).
- Створення і редагування замовлення з динамічними рядками; помилки 400 показуються біля полів, конфлікт 409 окремим повідомленням.
- Видалення з підтвердженням у рядку, підтвердження замовлення.
- Скасування запиту, якщо його замінив новіший або користувач пішов зі сторінки.
- Обробка збоїв: Api недоступний, 404, 400.

### Порожній список для демонстрації

```powershell
Remove-Item src/Api/data/app.db*
$env:Seed__DemoData = "false"
dotnet run --project src/Api --urls http://localhost:5080
```

Після демонстрації: `Remove-Item Env:Seed__DemoData`.

### Тести

```powershell
dotnet test
```

Core.Tests: 56, Api.Tests: 23, Infrastructure.Tests: 9, Web.Tests: 14. Разом 102.

\