# CrossApp — Бібліотечна система

Наскрізний навчальний проєкт з крос-платформного програмування на базі .NET 10.
Предметна область: «Бібліотека» (`Book`, `BookCopy`, `Reader`, `Loan`).

## Структура рішення

```text
CrossApp/
├── .editorconfig             # Єдині правила форматування та аналізаторів коду
├── .dockerignore             # Що НЕ потрапляє в build context (bin, obj, .git, *.db, ...)
├── .env.example              # Шаблон змінних для docker compose (порти, назва БД, тег образу)
├── Directory.Build.props     # Спільні налаштування збірки (Nullable, TreatWarningsAsErrors)
├── Dockerfile                # Multi-stage образ Api (sdk -> aspnet runtime)
├── docker-compose.yml        # Запуск усієї системи: api + web, том ./data
├── data/                     # Bind-mount том для SQLite у Docker (у Git лише .gitkeep)
├── docs/samples/             # Приклади файлів каталогу (JSON/CSV) з ранніх лабораторних
├── src/
│   ├── Api/                  # Minimal API (ASP.NET Core), OpenAPI, Scalar, ProblemDetails, DI
│   ├── Cli/                  # Точка входу CLI, конфігурація
│   ├── Contracts/            # Спільні DTO та контракти обміну даними
│   ├── Core/                 # Доменна модель, інтерфейси сховищ, винятки (чистий C#, без EF Core)
│   ├── Infrastructure/       # EF Core, AppDbContext, EfCatalogStore, SQLite, Migrations
│   └── Web/                  # Blazor-клієнт (Interactive Server) + власний Dockerfile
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
| GET | `/health` | Перевірка стану API та доступності БД (`AddHealthChecks` + `AddDbContextCheck`) | — | 200, 503 |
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
При кожному старті (у будь-якому середовищі, зокрема `Production` у Docker) сервіс автоматично застосовує міграції (`Database.Migrate()`). У середовищі `Development` порожня база додатково заповнюється початковими даними.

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

## Запуск у Docker

Вимоги: Docker Engine з плагіном Compose (Docker Desktop, Podman або Docker у WSL2 / Linux / macOS). .NET SDK на хості **не потрібен** — усе збирається всередині контейнера.

### Швидкий старт

```bash
cp .env.example .env          # необов'язково: без .env діють значення за замовчуванням
docker compose up --build     # збірка образів і запуск api + web (з -d — у фоні)
```

| Що | Адреса з хоста |
|---|---|
| Health check | http://localhost:8080/health → `{"status":"ok","checks":{"database":"Healthy"}}` |
| Scalar UI | http://localhost:8080/scalar/v1 (вмикається `OPENAPI_ENABLED=true`) |
| OpenAPI JSON | http://localhost:8080/openapi/v1.json |
| REST API | http://localhost:8080/api/v1/books |
| Blazor Web | http://localhost:5090 |

### Команди

| Команда | Призначення |
|---|---|
| `docker compose up --build` | Збірка та запуск (з `-d` — у фоні, з `--wait` — дочекатися `healthy`) |
| `docker compose ps` | Стан сервісів (`api` має бути `Up (healthy)`) |
| `docker compose logs -f api` | Логи Api: старт Kestrel на `:8080`, застосовані міграції |
| `docker compose restart api` | Перезапуск контейнера без перестворення |
| `docker compose down` | Зупинка та видалення контейнерів — **дані в `./data` лишаються** |
| `docker compose down -v` | Те саме + видалення named volumes (у цьому проєкті БД у bind mount `./data`, тож файл БД лишиться; для named volume це було б безповоротне видалення даних) |
| `docker compose build --no-cache` | Перезбирання без кешу шарів |
| `docker images` | Розмір образів (`crossapp-api` ≈ 105 MB стиснутого вмісту — розмір aspnet runtime, а не SDK) |

Приклад CRUD-сценарію з хоста (bash):

```bash
curl -i http://localhost:8080/health
curl -X POST http://localhost:8080/api/v1/books \
     -H "Content-Type: application/json" \
     -d '{"isbn":"978-617-12345-6","title":"Кобзар","year":1840,"author":"Тарас Шевченко","copies":2}'
curl -G http://localhost:8080/api/v1/books --data-urlencode "search=Кобзар"
```

Перевірка персистентності: `POST` → `docker compose down` → `docker compose up -d` → `GET` повертає ту саму книгу, а файл `./data/app.db` існує на хості.

### Як це влаштовано

**Dockerfile (multi-stage):**
1. Етап `build` (`mcr.microsoft.com/dotnet/sdk:10.0`): спочатку копіюються лише `*.sln`, `Directory.Build.props` та `*.csproj` і виконується `dotnet restore` — цей шар кешується й не перебудовується при зміні `.cs`-файлів. Потім `COPY . .` і `dotnet publish -c Release`.
2. Етап `final` (`mcr.microsoft.com/dotnet/aspnet:10.0`): лише ASP.NET Core Runtime і результат `publish`. SDK, компілятор, вихідний код, `obj` і NuGet-кеш у фінальний образ не потрапляють.

**Що в образі, а що поза ним:**
- В образі: скомпільований Api та .NET Runtime.
- Поза образом: конфігурація (змінні `environment` у compose / `.env`), дані (том `./data:/app/data`), порти (`ports`).

**Конфігурація через змінні середовища** (подвійне `__` = роздільник секцій `:`):

| Змінна (compose) | Ключ конфігурації | Значення в контейнері |
|---|---|---|
| `ASPNETCORE_URLS` | — | `http://+:8080` (слухати всі інтерфейси контейнера) |
| `ASPNETCORE_ENVIRONMENT` | — | `Production` |
| `ConnectionStrings__AppDb` | `ConnectionStrings:AppDb` | `Data Source=/app/data/${DB_NAME}` |
| `Cors__WebOrigin` | `Cors:WebOrigin` | `http://localhost:${WEB_PORT}` |
| `OpenApi__Enabled` | `OpenApi:Enabled` | вмикає Scalar/OpenAPI у `Production` |
| `Api__BaseUrl` (web) | `Api:BaseUrl` | `http://api:8080` — ім'я сервісу в мережі compose |

Змінити порт чи рядок підключення можна **без перезбирання образу** — у `.env` або змінною оболонки, після чого виконати `docker compose up -d`.

**Файл `.env`** (шаблон — `.env.example`, сам `.env` у `.gitignore`): `API_PORT`, `WEB_PORT`, `DB_NAME`, `OPENAPI_ENABLED`, `IMAGE_PREFIX`, `IMAGE_TAG`. У compose вони підставляються як `${API_PORT:-8080}`, тож проєкт запускається і без `.env`. Справжніх секретів у проєкті немає. У продакшені їх передавали б через Docker secrets / секрети CI / Key Vault, а не через файли в Git.

**Міграції:** застосовуються при старті Api (`Database.Migrate()` у `Program.cs`, варіант «а»). Для навчального проєкту з однією реплікою це найпростіше: образ не потребує `dotnet-ef`, а порожній том одразу отримує схему. EF Core бере ексклюзивне блокування `__EFMigrationsLock`, тому паралельний старт кількох реплік не зламає схему.

**Health check:** `/health` використовує вбудований механізм `AddHealthChecks()` + `AddDbContextCheck<AppDbContext>()` і повертає `503`, якщо БД недоступна. У compose налаштовано `healthcheck`. В образі `aspnet` немає `curl`/`wget`, тому HTTP-запит робиться засобами `bash` (`/dev/tcp`), а образ не збільшується. Сервіс `web` стартує лише після того, як `api` стане `healthy` (`depends_on: condition: service_healthy`).

### Якщо порт зайнятий

Змініть **ліву** (хостову) частину відображення портів — код і образ не змінюються:

```bash
# у .env
API_PORT=8081
# або разово
API_PORT=8081 docker compose up -d
```

Це еквівалентно `ports: - "8081:8080"`: всередині контейнера Api так само слухає `8080`, а з хоста він доступний на `http://localhost:8081`.

### Як Web звертається до Api

- **Web у контейнері** (сервіс `web` у compose): `Api__BaseUrl=http://api:8080`. У мережі compose хостом є ім'я сервісу, а не `localhost`.
- **Web локально** (`dotnet run --project src/Web`), а Api — у контейнері: базова адреса задається ключем `Api:BaseUrl` у `src/Web/appsettings.json` (за замовчуванням `http://localhost:5080`). Її можна перевизначити без зміни коду:
  ```powershell
  $env:Api__BaseUrl = "http://localhost:8080"
  dotnet run --project src/Web --urls http://localhost:5090
  ```

### Кросплатформність

- У `Dockerfile` і `docker-compose.yml` немає абсолютних Windows-шляхів і зворотних слешів. Шляхи в `COPY` відповідають регістру реальних каталогів (Linux-образ чутливий до регістру).
- `.editorconfig` задає `end_of_line = lf`, а `.dockerignore` відсікає Windows-артефакти `bin/`/`obj/`.
- Збірка не залежить від локального NuGet-кешу: `docker builder prune -af && docker compose build` проходить з нуля.
- Перевірено в Docker Engine у WSL2 (Debian) зі збиранням безпосередньо з `/mnt/c/...`.

### Мультиплатформна збірка (amd64 + arm64)

```bash
docker buildx build --platform linux/amd64,linux/arm64 -t crossapp-api:multiarch --load .
docker image ls --tree crossapp-api:multiarch
```

Навіщо: той самий тег працює і на звичайних x86-64 серверах/ПК, і на ARM (Apple Silicon, Raspberry Pi, AWS Graviton). Docker автоматично завантажує варіант під архітектуру хоста. Етап `build` запускається з `--platform=$BUILDPLATFORM`, а код крос-компілюється через `dotnet publish -a $TARGETARCH`, тому емуляція QEMU не потрібна. Фінальний етап не містить `RUN`. (`--load` для кількох платформ вимагає containerd image store; інакше використовуйте `--push` у реєстр.)

### Публікація в GitHub Container Registry (вручну)

```bash
# 1. Personal Access Token (classic) зі scope write:packages
echo "$GHCR_TOKEN" | docker login ghcr.io -u <github-user> --password-stdin

# 2а. Один образ: зібрати через compose з префіксом GHCR і запушити
IMAGE_PREFIX=ghcr.io/<github-user>/crossapp IMAGE_TAG=lab14 docker compose build
docker push ghcr.io/<github-user>/crossapp-api:lab14

# 2б. Або одразу мультиплатформний образ
docker buildx build --platform linux/amd64,linux/arm64 \
  -t ghcr.io/<github-user>/crossapp-api:lab14 --push .
```

Мітка `org.opencontainers.image.source` у Dockerfile прив'язує пакет до репозиторію на GitHub. Новий пакет у GHCR за замовчуванням приватний, видимість змінюється в налаштуваннях пакета. На тижні 16 ці кроки виконуватиме CI (GitHub Actions) замість ручного `docker push`.
