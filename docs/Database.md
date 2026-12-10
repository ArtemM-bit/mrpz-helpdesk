# Схема бази даних

Helpdesk API використовує PostgreSQL 17 як єдину базу даних. Docker Compose запускає PostgreSQL і налаштовує API через змінні середовища; API застосовує міграції під час запуску. Дивіться [інструкцію запуску в Docker Compose](../README.md#запуск-у-docker-compose) та [локального запуску](../README.md#локальний-запуск-із-postgresql).

Налаштуйте `PostgreSQL__Host`, `PostgreSQL__Port`, `PostgreSQL__Database`, `PostgreSQL__Username` і `PostgreSQL__Password` у середовищі застосунку. Не зберігайте реальні паролі в репозиторії. Для ручного застосування міграцій задайте ті самі змінні та виконайте з кореня репозиторію:

```powershell
dotnet ef database update --project Support.Api --startup-project Support.Api --context SupportDbContext
```

Початкова PostgreSQL-міграція створює таблиці `Categories`, `Tickets`, `Users` і `TicketComments`, індекси, зовнішні ключі та демонстраційні категорії й користувачів. Подальші схеми змінюються новими міграціями EF Core для `SupportDbContext`.
