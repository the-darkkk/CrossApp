# CrossApp — Бібліотечна система

Наскрізний навчальний проєкт з крос-платформного програмування на базі .NET 10.
Предметна область: «Бібліотека» (`Book`, `BookCopy`, `Reader`, `Loan`).

## Структура рішення

```text
CrossApp/
├── .editorconfig             # Єдині правила форматування та аналізаторів коду
├── Directory.Build.props     # Спільні налаштування збірки (Nullable, TreatWarningsAsErrors)
├── src/
│   ├── Api/                  # Minimal API (ASP.NET Core), OpenAPI, Scalar, ProblemDetails, DI
│   ├── Cli/                  # Точка входу CLI, конфігурація
│   ├── Contracts/            # Спільні DTO та контракти обміну даними
│   ├── Core/                 # Доменна модель, інтерфейси сховищ, винятки (чистий C#, без EF Core)
│   ├── Infrastructure/       # EF Core, AppDbContext, EfCatalogStore, SQLite, Migrations
│   └── Web/                  # Blazor-клієнт (Interactive Server)
└── tests/
    ├── Api.Tests/            # Інтеграційні тести API та EfCatalogStore
    └── Core.Tests/           # xUnit тести домену, сервісів та архітектурних обмежень
```

## Архітектура та напрямок залежностей

Залежності в рішенні спрямовані всередину — до доменної моделі (`Core`):

* `Core` — нічого з проєктів рішення не використовує (не має залежностей від EF Core чи ASP.NET).
* `Contracts` — незалежні DTO-контракти для взаємодії між `Api` та клієнтами.
* `Infrastructure -> Core` — реалізація збереження даних через EF Core та SQLite (`AppDbContext`, `EfCatalogStore`).
* `Api -> Core, Infrastructure, Contracts` — REST API, валідація, мапінг, обробка помилок та композиція залежностей (DI).
* `Cli -> Core` — консольний клієнт для імпорту/експорту та аналітичних звітів.
* `Web -> Contracts` — вебклієнт Blazor, який взаємодіє з `Api` виключно по HTTP.
* `Core.Tests -> Core` — модульні тести бізнес-логіки та тест-вартовий архітектурних залежностей.
* `Api.Tests -> Api, Contracts` — інтеграційні тести HTTP-ендпоінтів.

## Запуск та конфігурація

```bash
# Експорт колекції у JSON
dotnet run --project src/Cli -- export

# Імпорт колекції з JSON
dotnet run --project src/Cli -- import

# Перевизначення шляху до даних (PowerShell)
$env:CROSSAPP_DATA_PATH = "custom_data"
dotnet run --project src/Cli -- export
Remove-Item Env:\CROSSAPP_DATA_PATH

# Перевизначення вкладеного ключа (PowerShell)
$env:CROSSAPP_Storage__FileName = "catalog.json"
dotnet run --project src/Cli -- export
Remove-Item Env:\CROSSAPP_Storage__FileName

# Приклад для bash:
# CROSSAPP_DATA_PATH=/tmp/data dotnet run --project src/Cli -- export
# CROSSAPP_Integration__ApiKey=prod-key dotnet run --project src/Cli -- export

# Перевірка форматування, збірка без попереджень та запуск тестів
dotnet format --verify-no-changes
dotnet build -warnaserror
dotnet test
```

## Таблиця ключів конфігурації

| Ключ конфігурації | Змінна середовища | За замовчуванням | Опис |
|---|---|---|---|
| `EnvironmentName` | `CROSSAPP_ENVIRONMENT` | `Development` | Профіль середовища (`Development` / `Production`) |
| `Storage:DataPath` | `CROSSAPP_Storage__DataPath` або `CROSSAPP_DATA_PATH` | `data` | Каталог розміщення файлів даних |
| `Storage:FileName` | `CROSSAPP_Storage__FileName` | `items.json` | Назва файлу каталогу |
| `Logging:MinimumLevel` | `CROSSAPP_Logging__MinimumLevel` | `Information` (dev: `Debug`) | Рівень деталізації логів |
| `Library:LoanDays` | `CROSSAPP_Library__LoanDays` | `14` (dev: `21`) | Термін видачі книги у днях |
| `Integration:ApiKey` | `CROSSAPP_Integration__ApiKey` | `local-dev-key` (user-secrets) | API-ключ інтеграції (поза репозиторієм) |

## Особливості реалізації

1. **Профілі `Development` та `Production`**:
   - `appsettings.json` містить базові налаштування (рівень логування `Information`, термін видачі 14 днів).
   - `appsettings.Development.json` перекриває параметри для розробки (рівень `Debug`, термін видачі 21 день).
   - Змінна `CROSSAPP_ENVIRONMENT` визначає активний профіль.

2. **Кросплатформні шляхи**:
   - Для побудови шляхів використано `Path.Combine`, який підставляє коректний системний роздільник (`\` для Windows, `/` для Linux/macOS).
   - Відносний шлях `DataPath` резолвиться від `AppContext.BaseDirectory`, завдяки чому файл даних однаковий незалежно від того, з якої поточної папки (`cwd`) запущено програму.

3. **Атомарний запис JSON**:
   - У `FileCatalogStore` дані спочатку записуються в тимчасовий файл `items.json.tmp`, після чого замінюють основний через `File.Move(tmp, path, overwrite: true)`. Це гарантує цілісність даних при раптових збоях.
   - Використано `JavaScriptEncoder.UnsafeRelaxedJsonEscaping`, щоб українські літери записувалися як UTF-8 символи, а не екранувалися в `\uXXXX`.

4. **User-secrets**:
   - Зберігаються поза репозиторієм: на Windows у `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`.
   - У `Cli.csproj` міститься лише ідентифікатор `<UserSecretsId>`, ключ `Integration:ApiKey` у Git не потрапляє. У консоль виводиться лише факт присутності та довжина ключа.

## Доменні інваріанти

| № | Правило (інваріант) | Опис обмеження | Виняток | Метод |
|:---:|---|---|---|---|
| 1 | Валідація обов'язкових ключів | `Id`, `Isbn`, `Title`, `FullName` не можуть бути порожніми | `ArgumentException` | Фабричні методи `Create` / `Open` |
| 2 | Межі року видання | Рік книги повинен бути в діапазоні від 1450 до поточного року | `ArgumentOutOfRangeException` | `Book.Create` |
| 3 | Унікальність примірників | Заборонено додавати примірник із дубльованим `Id` у межах однієї книги | `DomainException` | `Book.AddCopy` |
| 4 | Захист від повторної видачі | Неможливо видати примірник, який уже має стан `IsIssued == true` | `DomainException` | `BookCopy.Issue`, `Loan.Open` |
| 5 | Захист від некоректного повернення | Неможливо повернути примірник, який не значиться виданим | `DomainException` | `BookCopy.Return`, `Loan.Close` |
| 6 | Хронологія дат видачі | Дата повернення книги не може передувати даті видачі | `ArgumentOutOfRangeException` | `Loan.Close`, `Loan.FromDto` |
| 7 | Ліміт видач читача (2 сутності) | Заборонено оформляти видачу, якщо читач уже має >= 5 відкритих видач | `DomainException` | `Loan.Open` |
| 8 | Контроль переходів станів | Дозволені лише переходи `Active -> Closed` та `Active -> Cancelled` | `DomainException` | `Loan.TransitionTo` |

## Minimal API

Запуск сервісу:
```bash
dotnet run --project src/Api
```
- Документація Scalar UI: `http://localhost:5080/scalar/v1`
- OpenAPI JSON: `http://localhost:5080/openapi/v1.json`

### Контракти та обробка помилок
- Серіалізація JSON явно налаштована у стилі `camelCase` (`JsonNamingPolicy.CamelCase`).
- Усі помилки API (`400 Bad Request`, `404 Not Found`, `409 Conflict`) повертаються в єдиному стандартному форматі **RFC 9457 `ProblemDetails`** (`application/problem+json`). Доменні винятки `DomainException` перехоплюються через `IExceptionHandler` і трансформуються у відповідь `409 Conflict` без витоку stack trace у `Production`.

### Маршрути API

| Метод | Маршрут | Опис | Тіло запиту | Коди |
|---|---|---|---|---|
| GET | `/health` | Перевірка стану API | — | 200 |
| GET | `/api/v1/books` | Список книг (`search`, `author`, `sortBy`, `sortDesc`, `page`, `pageSize`) | — | 200 |
| GET | `/api/v1/books/{id}` | Книга за ID | — | 200, 404 |
| GET | `/api/v1/books/low-stock` | Книги з залишком примірників менше порогу (`threshold`) | — | 200 |
| POST | `/api/v1/books` | Створення книги | JSON (`isbn`, `title`, `year`, `author`, `copies`) | 201, 400, 409 |
| PUT | `/api/v1/books/{id}` | Оновлення книги | JSON (`isbn`, `title`, `year`, `author`, `copies`) | 200, 400, 404, 409 |
| DELETE | `/api/v1/books/{id}` | Видалення книги | — | 204, 404 |

### Версіонування маршрутів (`/api/v1/...`)
Усі ендпоінти каталогу версіоновані під префіксом `/api/v1/`. У разі внесення несумісних змін до структури DTO або семантики відповідей контракт `v1` залишається замороженим для зворотної сумісності наявних клієнтів, а нова версія розгортається паралельно за маршрутом `/api/v2/...` із попереднім періодом підтримки та оголошенням `v1` застарілою (deprecated) перед виведенням з експлуатації.

## База даних SQLite та EF Core

Постійне сховище даних SQLite за допомогою Entity Framework Core.
- **Підключення:** ключ `ConnectionStrings:AppDb` у `appsettings.json` (за замовчуванням `Data Source=data/app.db`).
- **Сховище:** `EfCatalogStore` (реалізує `ICatalogStore` та `IAsyncCatalogStore`), зареєстровано як `Scoped`.
- **Контекст:** `AppDbContext` (`Scoped`), моделі зберігання: `BookRow` 1:N `CopyRow` (каскадне видалення `DeleteBehavior.Cascade`).

### Міграція бд

```bash
# Створення нової міграції
dotnet ef migrations add <MigrationName> --project src/Infrastructure --startup-project src/Api

# Застосування міграцій до бази даних
dotnet ef database update --project src/Infrastructure --startup-project src/Api

# Перегляд таблиць у SQLite
sqlite3 src/Api/data/app.db ".tables"
```

### Скидання бд

```bash
# 1. Видалити файл бази даних (PowerShell)
Remove-Item src\Api\data\app.db* -Force

# 2. Наново накатити схему з міграцій
dotnet ef database update --project src/Infrastructure --startup-project src/Api
```
При запуску в середовищі `Development` сервіс автоматично застосовує міграції (`Database.Migrate()`) та заповнює базу початковими даними при першому старті.

## Веб-інтерфейс

### Архітектура та режим виконання
- **Обраний режим:** Blazor Web App у режимі **Interactive Server** (`@rendermode InteractiveServer`).
- **Де виконується код:** увесь C#-код компонентів та типізований `BooksApiClient` виконуються на стороні сервера `src/Web`, а оновлення DOM передаються у браузер клієнта через постійне з'єднання **SignalR**.
- **Взаємодія з API та CORS:** `src/Web` не має посилання на `Infrastructure` чи базу даних SQLite і взаємодіє з `src/Api` виключно через HTTP-контракт (`src/Contracts`). Оскільки в режимі Interactive Server запити до API виконуються server-to-server, браузерний CORS їх не блокує, проте в `src/Api` налаштовано політику CORS для origin вебклієнта (`Cors:WebOrigin`) на випадок використання браузерних клієнтів (Blazor WebAssembly / SPA).

### Конфігурація
- **`src/Api/appsettings.json`**:
  - `ConnectionStrings:AppDb` — шлях до файлу БД SQLite (`Data Source=data/app.db`).
  - `Cors:WebOrigin` — дозволений origin вебклієнта (`http://localhost:5090`).
- **`src/Web/appsettings.json`**:
  - `Api:BaseUrl` — базова адреса REST API (`http://localhost:5080`).

### Запуск застосунку (два процеси)
1. **Термінал 1 — запуск REST API (порт `5080`):**
   ```bash
   dotnet run --project src/Api --urls http://localhost:5080
   ```
   *(Документація Scalar UI доступна за адресою `http://localhost:5080/scalar/v1`)*

2. **Термінал 2 — запуск Blazor-клієнта (порт `5090`):**
   ```bash
   dotnet run --project src/Web --urls http://localhost:5090
   ```

### Скріншот інтерфейсу
![Каталог книг у Blazor UI](docs/screenshot_web.png)