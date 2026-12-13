# Support Helpdesk API

REST API служби підтримки на .NET 10. Через API можна створити заявку, призначити виконавця, змінити статус і переглянути коментарі.

## Запуск у Docker Compose

Запустіть Docker Desktop у режимі Linux-контейнерів. У PowerShell відкрийте корінь репозиторію та створіть `.env`, якщо його ще немає.

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
```

Заповніть у `.env` унікальні паролі для PostgreSQL і pgAdmin перед першим запуском; `.env.example` навмисно не містить значень паролів. Зберігайте їх лише локально або в менеджері секретів — Git ігнорує `.env`. PostgreSQL бере `POSTGRES_DB`, `POSTGRES_USER` і `POSTGRES_PASSWORD` під час першої ініціалізації тому, а pgAdmin створює початковий обліковий запис із `PGADMIN_DEFAULT_EMAIL` та `PGADMIN_DEFAULT_PASSWORD`.

```powershell
docker compose config --quiet
docker compose up -d --build
docker compose ps
```

| Сервіс | Адреса | Призначення |
| --- | --- | --- |
| `api` | [http://localhost:8080/swagger](http://localhost:8080/swagger) | Web API та Swagger UI |
| `db` | `db:5432` у мережі Compose | PostgreSQL 17, дані зберігаються в томі `postgres_data` |
| `pgadmin` | [http://localhost:5050](http://localhost:5050) | Вебінтерфейс PostgreSQL, налаштування зберігаються в томі `pgadmin_data` |

`Dockerfile` спочатку збирає API в образі .NET SDK і копіює результат у фінальний образ ASP.NET Core. Compose створює спільну мережу, де `db` є DNS-іменем PostgreSQL. Перевірка `pg_isready` визначає, коли база готова приймати з’єднання. Після цього API підключається через Npgsql і застосовує міграцію PostgreSQL з початковими категоріями та користувачами.

### Підключення pgAdmin

Увійдіть у pgAdmin з `PGADMIN_DEFAULT_EMAIL` і `PGADMIN_DEFAULT_PASSWORD` із `.env`. Натисніть **Servers → Register → Server** і заповніть поля.

| Поле pgAdmin | Значення |
| --- | --- |
| General → Name | `Helpdesk` |
| Connection → Host name/address | `db` |
| Connection → Port | `5432` |
| Connection → Maintenance database | Значення `POSTGRES_DB`, у зразку `supportdb` |
| Connection → Username | Значення `POSTGRES_USER`, у зразку `support` |
| Connection → Password | Значення `POSTGRES_PASSWORD` |

Після підключення відкрийте **Databases → supportdb → Schemas → public → Tables**. Там будуть `Categories`, `Tickets`, `Users`, `TicketComments` і таблиця історії міграцій.

### Перевірка API та збереження даних

1. Відкрийте Swagger, виконайте `POST /api/tickets` із JSON зі зразка нижче та скопіюйте `id` із відповіді `201 Created`.
2. Виконайте `GET /api/tickets/{id}`. У pgAdmin відкрийте таблицю `Tickets` через **View/Edit Data → All Rows** і знайдіть цей `id`.
3. Зупиніть і створіть контейнери заново. `docker compose down` зберігає іменовані томи. Прапорець `--volumes` видаляє їх разом із даними.

   ```powershell
   docker compose down
   docker compose up -d
   docker compose ps
   ```

4. Повторіть `GET /api/tickets/{id}` із тим самим `id`. Очікуваний результат — `200 OK` і та сама заявка. Це перевіряє, що дані залишилися в томі після створення нового контейнера PostgreSQL.

Якщо Swagger ще не відкривається, перевірте стан сервісів через `docker compose ps` і перегляньте журнали командою `docker compose logs api db pgadmin`.

## Локальний запуск із PostgreSQL

Для запуску потрібні .NET 10 SDK і PostgreSQL 17. API читає параметри підключення зі змінних середовища `PostgreSQL__Host`, `PostgreSQL__Port`, `PostgreSQL__Database`, `PostgreSQL__Username` і `PostgreSQL__Password`. Наприклад, у PowerShell задайте їх для локальної бази даних:

```powershell
$env:PostgreSQL__Host = "localhost"
$env:PostgreSQL__Port = "5432"
$env:PostgreSQL__Database = "supportdb"
$env:PostgreSQL__Username = "support"
$env:PostgreSQL__Password = "<your-local-password>"
```

Після налаштування змінних у тому самому вікні відновіть залежності та запустіть API в профілі `http`:

```powershell
dotnet restore Support.slnx
dotnet run --project Support.Api --launch-profile http
```

Під час запуску API застосує міграції PostgreSQL та додасть початкові категорії й користувачів. Якщо потрібно застосувати міграції окремо, встановіть EF Core CLI командою `dotnet tool install --global dotnet-ef --version 10.0.13` і скористайтеся [інструкцією для бази даних](docs/Database.md).

Базова адреса API — `http://localhost:5132`. У середовищі `Development` доступний [Swagger UI](http://localhost:5132/swagger), де можна переглядати маршрути, схеми, приклади запитів і відповідей та виконувати запити через **Try it out → Execute**. Профілі `http` та `https` налаштовані відкривати сторінку `swagger` у браузері. Для профілю `https` адреса Swagger UI — `https://localhost:7230/swagger`.

Swagger UI використовує наявну [специфікацію OpenAPI](http://localhost:5132/openapi/v1.json). Swagger UI та специфікація доступні лише в `Development`.

## Маршрути API

У маршрутах нижче `{id}` — UUID заявки, який повертає `POST /api/tickets`. Для запитів із JSON вкажіть заголовок `Content-Type: application/json`.

### `POST /api/tickets`

Створює заявку зі статусом `0` (`New`). Сервер генерує `id` і `createdAt`.

| Поле | Тип JSON | Обов’язкове | Правило |
| --- | --- | --- | --- |
| `title` | Рядок | Так | Від 1 до 150 символів. |
| `description` | Рядок | Так | Від 1 до 4000 символів. |
| `categoryId` | Ціле число | Так | ID наявної категорії. Початкові ID — від `1` до `5`. |
| `priority` | Ціле число | Ні | `0` (`Low`, за замовчуванням), `1` (`Medium`), `2` (`High`), `3` (`Critical`). |

API перевіряє максимальну довжину `title` і `description` до обрізання пробілів. Перед збереженням обрізає пробіли по краях і перевіряє, що поля залишилися непорожніми.

**Приклад запиту**

```http
POST /api/tickets
Content-Type: application/json

{
  "title": "Не працює принтер",
  "description": "Принтер не друкує після заміни картриджа.",
  "categoryId": 1,
  "priority": 2
}
```

**Відповіді**

| Код | Значення |
| --- | --- |
| `201 Created` | Заявку створено. Заголовок `Location` містить `/api/tickets/{id}`, а тіло — створену заявку. |
| `400 Bad Request` | Запит або значення поля некоректні. |
| `500 Internal Server Error` | Сталася помилка під час роботи з базою даних. |

**Приклад тіла відповіді `201`**

```json
{
  "id": "6f9619ff-8b86-d011-b42d-00cf4fc964ff",
  "title": "Не працює принтер",
  "description": "Принтер не друкує після заміни картриджа.",
  "categoryId": 1,
  "priority": 2,
  "status": 0,
  "createdAt": "2026-11-18T10:30:00+00:00",
  "assigneeId": null,
  "resolvedAt": null
}
```

Помилки, які виявив сервіс, повертаються як об’єкт із повідомленнями за полями. Наприклад, для невідомої категорії відповідь `400` містить `{"CategoryId":["Вказано невідому категорію."]}`. Помилки, які ASP.NET Core виявив ще до виклику сервісу, повертаються у форматі `ValidationProblemDetails` із полем `errors`.

### `GET /api/tickets/{id}`

Повертає збережену заявку за ID. Тіло запиту не потрібне.

```http
GET /api/tickets/6f9619ff-8b86-d011-b42d-00cf4fc964ff
```

- `200 OK` — знайдена заявка у тому самому форматі, що й відповідь на `POST /api/tickets`.
- `404 Not Found` — заявки з таким ID немає.

### `GET /api/tickets`

Повертає масив заявок. Усі параметри необов’язкові; різні фільтри комбінуються через **AND**, а `Search` шукає текст у заголовку або описі (**OR**). Результат без збігів — `200 OK` з порожнім масивом `[]`.

| Параметр | Тип | Допустимі значення та поведінка |
| --- | --- | --- |
| `Search` | Рядок | Пошук без урахування регістру в `Title` або `Description`. Пробіли по краях обрізаються, порожнє чи пробільне значення ігнорується; спеціальні символи SQL `LIKE` шукаються буквально. |
| `CategoryId` | Ціле число | Додатний ID категорії; початкові ID — `1`–`5`. Невідомий додатний ID не є помилкою й не дає збігів. |
| `Priority` | Ціле число | Визначений код: `0` (`Low`), `1` (`Medium`), `2` (`High`), `3` (`Critical`). |
| `Status` | Ціле число | Визначений код: `0` (`New`), `1` (`InProgress`), `2` (`Resolved`), `3` (`Closed`). |
| `AssigneeId` | Ціле число | Додатний ID відповідального працівника. Невідомий додатний ID не є помилкою й не дає збігів. Не можна передавати разом із `OnlyUnassigned=true`. |
| `OnlyUnassigned` | Boolean | `true` залишає лише заявки з `AssigneeId = null`; `false` або відсутність параметра не додає фільтр. Не можна передавати разом із `AssigneeId`. |
| `SortDirection` | Рядок | `asc` або `desc`; регістр і пробіли по краях не мають значення. За замовчуванням — `desc`. Сортує за `CreatedAt`; при однаковій даті `Id` сортується за зростанням в обох напрямках. |
| `Limit` | Ціле число | Необов’язкове максимальне число результатів після фільтрації та сортування: від `1` до `100`. Без параметра повертаються всі відповідні заявки. |

Некоректні значення параметрів, недодатні `CategoryId` чи `AssigneeId`, конфлікт `OnlyUnassigned=true` з `AssigneeId`, невизначені коди статусу/пріоритету, недопустимий `Limit` або `SortDirection`, відмінний від `asc` і `desc`, повертають `400 Bad Request` у форматі `ValidationProblemDetails`. Без `Limit` повертаються всі заявки, що відповідають фільтрам.

**Текстовий пошук** — шукає слово в заголовку або описі:

```http
GET /api/tickets?Search=принтер
```

Приклад відповіді `200 OK` (елемент містить усі поля DTO заявки):

```json
[
  {
    "id": "6f9619ff-8b86-d011-b42d-00cf4fc964ff",
    "title": "Не працює принтер",
    "description": "Принтер не друкує документи після заміни картриджа.",
    "categoryId": 1,
    "priority": 2,
    "status": 0,
    "createdAt": "2026-01-15T10:30:00+00:00",
    "assigneeId": null,
    "resolvedAt": null
  }
]
```

**Комбіновані фільтри** — заявка має одночасно відповідати кожному переданому параметру:

```http
GET /api/tickets?CategoryId=1&Status=0&Priority=2
```

**Відповідальний** — після призначення виконавця запит може виглядати так:

```http
GET /api/tickets?CategoryId=1&AssigneeId=2
```

**Непризначені заявки** — можна поєднати цей фільтр з іншими, наприклад отримати нові заявки без відповідального:

```http
GET /api/tickets?OnlyUnassigned=true&Status=0
```

**Сортування** — `asc` повертає старіші заявки першими; `desc` — новіші першими:

```http
GET /api/tickets?SortDirection=asc
GET /api/tickets?SortDirection=desc
```

**Порожній результат** (наприклад, тексту немає в жодному заголовку чи описі):

```http
GET /api/tickets?Search=невідомий-текст-123
```

```json
[]
```

### `PATCH /api/tickets/{id}/assignee`

Призначає або замінює виконавця. У полі `assigneeId` передайте цілий ID працівника підтримки. Початковий працівник підтримки має ID `2`.

```http
PATCH /api/tickets/6f9619ff-8b86-d011-b42d-00cf4fc964ff/assignee
Content-Type: application/json

{"assigneeId": 2}
```

- `200 OK` — оновлена заявка з новим `assigneeId`.
- `400 Bad Request` — користувача з таким ID немає або він не є працівником підтримки.
- `404 Not Found` — заявку не знайдено.
- `409 Conflict` — заявку закрито.

### `PATCH /api/tickets/{id}/priority`

Змінює пріоритет незакритої заявки. Обов’язкове поле `priority` приймає числові значення `0` (`Low`), `1` (`Medium`), `2` (`High`) або `3` (`Critical`). Успішна відповідь повертає оновлену заявку; нове значення зберігається та повертається під час подальшого отримання заявки. Повторне встановлення поточного пріоритету для незакритої заявки також повертає успіх.

```http
PATCH /api/tickets/6f9619ff-8b86-d011-b42d-00cf4fc964ff/priority
Content-Type: application/json

{"priority": 2}
```

- `200 OK` — оновлена заявка.
- `400 Bad Request` — поле `priority` відсутнє або значення не належить діапазону `0`–`3`.
- `404 Not Found` — заявку не знайдено.
- `409 Conflict` — заявка закрита, навіть якщо запит встановлює поточний пріоритет.

### `PATCH /api/tickets/{id}/status`

Змінює статус заявки. У полі `status` передайте числовий код наступного статусу.

| Поточний статус | Наступний статус | Умова або результат |
| --- | --- | --- |
| `0` (`New`) | `1` (`InProgress`) | Заявці вже призначено виконавця. |
| `1` (`InProgress`) | `2` (`Resolved`) | Сервер записує поточний час UTC у `resolvedAt`. |
| `2` (`Resolved`) | `3` (`Closed`) | Значення `resolvedAt` зберігається. |

```http
PATCH /api/tickets/6f9619ff-8b86-d011-b42d-00cf4fc964ff/status
Content-Type: application/json

{"status": 1}
```

- `200 OK` — оновлена заявка.
- `400 Bad Request` — невідомий код статусу.
- `404 Not Found` — заявку не знайдено.
- `409 Conflict` — перехід заборонено або для переходу в `InProgress` бракує виконавця. Повторне встановлення поточного статусу також повертає `409`.

### `POST /api/tickets/{id}/comments`

Додає коментар до заявки, яка ще не має статусу `Closed`. Поле `text` має містити від 1 до 2000 символів після обрізання пробілів.

**Для локального запуску та Postman.** У середовищі `Development` можна додавати коментарі без авторизації: у Postman виберіть **Authorization → No Auth**, у **Headers** додайте `X-User-Id` зі значенням `1` (початковий користувач) або `2` (працівник підтримки), а в **Body → raw → JSON** передайте `text`. Профілі запуску `http` та `https` уже використовують `Development`. ID має належати наявному користувачу; без заголовка, з некоректним ID або невідомим користувачем API повертає `404`.

Для автентифікованого користувача API бере ID з `NameIdentifier`, і заголовок його не замінює. Поза `Development` заголовок `X-User-Id` ігнорується.

```http
POST /api/tickets/6f9619ff-8b86-d011-b42d-00cf4fc964ff/comments
Content-Type: application/json
X-User-Id: 1

{"text": "Після перезапуску принтер працює."}
```

- `201 Created` — створений коментар з полями `id`, `text`, `authorId` і `createdAt`. `Location` містить адресу списку коментарів цієї заявки.
- `400 Bad Request` — текст порожній або задовгий.
- `404 Not Found` — заявку не знайдено або API не вдалося визначити автора.
- `409 Conflict` — заявку закрито.

### `GET /api/tickets/{id}/comments`

Повертає коментарі заявки від найстарішого до найновішого. Коментарі з однаковим часом створення впорядковуються за `id`.

```http
GET /api/tickets/6f9619ff-8b86-d011-b42d-00cf4fc964ff/comments
```

`200 OK` містить масив коментарів. Якщо заявки або коментарів немає, відповідь містить `[]`.

### `GET /api/users/support`

Повертає працівників підтримки, яких можна призначити відповідальними за заявки.

```http
GET /api/users/support
```

До масиву потрапляють лише користувачі з `isSupportEmployee = true`. Елементи сортуються за `fullName` за зростанням і містять поля `id` та `fullName`. Якщо працівників підтримки немає, повертається порожній масив `[]`.

```json
[
  { "id": 2, "fullName": "Іван Петренко" }
]
```

`200 OK` — успішна відповідь; маршрут і схему також описано у Swagger.

### `GET /api/status`

Повертає `200 OK` з назвою застосунку, середовищем і поточним часом UTC. Цей маршрут не перевіряє підключення до бази даних.

```json
{
  "name": "Support.Api",
  "environment": "Development",
  "checkedAtUtc": "2026-11-18T10:30:00+00:00"
}
```

### `GET /api/statistics/categories`

Повертає всі наявні категорії за зростанням `categoryId`. Маршрут не приймає фільтрів. `ticketCount` охоплює всі збережені заявки незалежно від статусу та параметрів `GET /api/tickets`; категорії без заявок також включені з лічильником `0`.

Поля відповіді: `categoryId` (ціле число), `categoryName` (рядок) і `ticketCount` (ціле число). У початкових даних є п’ять категорій, але немає заявок; приклад нижче ілюструє відповідь для бази з чотирма заявками:

```http
GET /api/statistics/categories
```

```json
[
  { "categoryId": 1, "categoryName": "обладнання", "ticketCount": 2 },
  { "categoryId": 2, "categoryName": "програмне забезпечення", "ticketCount": 1 },
  { "categoryId": 3, "categoryName": "мережа", "ticketCount": 1 },
  { "categoryId": 4, "categoryName": "доступ до облікового запису", "ticketCount": 0 },
  { "categoryId": 5, "categoryName": "інше", "ticketCount": 0 }
]
```

### `GET /api/statistics/statuses`

Повертає статистику для всіх збережених заявок незалежно від фільтрів `GET /api/tickets`. Відповідь завжди містить чотири статуси в порядку числових кодів: `New` (0), `InProgress` (1), `Resolved` (2) і `Closed` (3). Для статусів без заявок `ticketCount` дорівнює `0`.

Кожен елемент містить `status` (числовий код), `statusName` (назва) та `ticketCount` (кількість заявок).

```http
GET /api/statistics/statuses
```

```json
[
  { "status": 0, "statusName": "New", "ticketCount": 5 },
  { "status": 1, "statusName": "InProgress", "ticketCount": 3 },
  { "status": 2, "statusName": "Resolved", "ticketCount": 0 },
  { "status": 3, "statusName": "Closed", "ticketCount": 1 }
]
```

## CI та публікація контейнера

GitHub Actions перевіряє pull request до `main` і push до `main`. Інтеграційні тести використовують PostgreSQL 17. Після успішних перевірок push до `main` окремий CD публікує образ `ghcr.io/artemm-bit/mrpz-helpdesk` у GitHub Container Registry. Деталі наведено в розділі [CI/CD у GitHub Actions](#cicd-у-github-actions).

## Як перевірити роботу

1. Створіть заявку через `POST /api/tickets` і збережіть `id` з відповіді.
2. Призначте виконавця `2` через `PATCH /api/tickets/{id}/assignee`.
3. Через `PATCH /api/tickets/{id}/status` послідовно встановіть `1`, `2` і `3`. Переконайтеся, що `resolvedAt` з’являється після статусу `2` і залишається тим самим після статусу `3`.
4. Перезапустіть API та виконайте `GET /api/tickets/{id}` з тим самим `id`. У відповіді мають бути збережений статус `3` і той самий виконавець.

Модульні тести запускаються командою `dotnet test Support.UnitTests/Support.UnitTests.csproj`. Для повного запуску інтеграційних тестів потрібен доступний PostgreSQL 17; задайте для нього ті самі `PostgreSQL__*` змінні середовища, що й для застосунку. Тести використовують окрему базу `supportdbtests` і створюють її за потреби, тому обліковий запис має право створювати бази даних. Запустіть усі перевірки з кореня репозиторію:

```powershell
dotnet test Support.slnx
```

## CI/CD у GitHub Actions

`.github/workflows/ci.yml` запускає три паралельні перевірки для Pull Request у `main` і push у `main`: збірку API з модульними тестами, збірку API з інтеграційними тестами PostgreSQL 17 та збірку Docker-образу без публікації. Тестові завдання відновлюють NuGet-пакети з кешем і зберігають звіти TRX в артефактах запуску, зокрема після помилки тестів. Інтеграційні тести самостійно створюють базу `supportdbtests` і застосовують міграції; окремий запуск API для підготовки БД не потрібний. Підсумкове завдання `validate` завершується успішно лише після успіху всіх трьох перевірок. Назва workflow залишається `CI`, щоб зберегти запуск CD і required status check `CI / validate`.

Пароль тестової БД береться лише з GitHub Actions Secret `CI_POSTGRES_PASSWORD`; резервних чи згенерованих паролів workflow не використовує. GitHub не надає repository secrets workflow із зовнішніх fork PR, тому для таких PR інтеграційні перевірки потребують довіреної гілки в цьому репозиторії або окремого безпечного запуску.

`.github/workflows/cd.yml` реагує на завершення CI, але публікує лише успішний CI для push у `main` із того самого репозиторію. CD перевіряє саме `head_sha` запуску CI й збирає його з кешем Docker. У GHCR публікується незмінний тег повного SHA; тег `latest` оновлюється лише якщо цей SHA все ще є поточним `main`. Одночасно виконується лише один CD. Після публікації зберігається Jira-коментар із посиланням на відповідний злитий PR. Розгортання на сервер не налаштоване.

У **Settings → Secrets and variables → Actions** налаштуйте такі значення. Усі три Secrets потрібні для відповідних workflow:

| Тип | Назва | Значення |
| --- | --- | --- |
| Secret | `CI_POSTGRES_PASSWORD` | Пароль для ізольованої тестової PostgreSQL у CI |
| Secret | `JIRA_EMAIL` | Email облікового запису Jira для API |
| Secret | `JIRA_API_TOKEN` | Jira API token цього облікового запису |
| Variable | `JIRA_BASE_URL` | Базова HTTPS-адреса Jira, наприклад `https://your-site.atlassian.net` |

Окремий GHCR secret не потрібен: CD використовує автоматичний `GITHUB_TOKEN`. У **Settings → Rules → Rulesets** (або налаштуваннях захисту гілки `main`) вручну додайте required status check `CI / validate`. Зміни `.github/workflows/ci.yml` можуть вимагати повторного вибору check після першого запуску CI. Дистанційний результат CI/CD доступний у вкладці **Actions** після push/PR; локальні перевірки не підтверджують віддалений запуск.
