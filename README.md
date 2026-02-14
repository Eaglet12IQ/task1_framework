# Mini Library API

Минимальный веб-сервис на ASP.NET Core для управления библиотекой книг.

## Запуск

### Требования
- .NET 8.0 SDK

### Запуск в development режиме

```
bash
dotnet run
```

Сервис будет доступен по адресу: http://localhost:5000

Swagger UI доступен по адресу: http://localhost:5000

## API Endpoints

### Получить список книг
```
GET /api/books
```

Параметры запроса (query string):
- `author` — фильтр по автору (частичное совпадение)
- `minPages` — минимальное количество страниц
- `maxPages` — максимальное количество страниц
- `sortBy` — сортировка: `title`, `author`, `pages`

Пример:
```
GET /api/books?author=Толстой&minPages=200&sortBy=pages
```

### Получить книгу по ID
```
GET /api/books/{id:guid}
```

Пример:
```
GET /api/books/550e8400-e29b-41d4-a716-446655440000
```

### Создать книгу
```
POST /api/books
```

Тело запроса (JSON):
```
json
{
  "title": "Война и мир",
  "author": "Лев Толстой",
  "pages": 1225
}
```

## Набор проверок (checks)

### 1. Проверка получения списка книг
```
bash
curl http://localhost:5000/api/books
```

Ожидаемый ответ: JSON-массив книг.

### 2. Проверка фильтрации по автору
```
bash
curl "http://localhost:5000/api/books?author=Толстой"
```

Ожидаемый ответ: только книги автора "Толстой".

### 3. Проверка получения книги по ID
```
bash
# Сначала создайте книгу, запомните ID из заголовка Location
curl -X POST http://localhost:5000/api/books \
  -H "Content-Type: application/json" \
  -d '{"title":"Тест","author":"Автор","pages":100}'
# Затем получите её по ID
curl http://localhost:5000/api/books/{id}
```

### 4. Проверка создания книги
```
bash
curl -X POST http://localhost:5000/api/books \
  -H "Content-Type: application/json" \
  -d '{"title":"Преступление и наказание","author":"Фёдор Достоевский","pages":671}'
```

Ожидаемый ответ: 201 Created с заголовком Location.

### 5. Проверка валидации — пустое название
```
bash
curl -X POST http://localhost:5000/api/books \
  -H "Content-Type: application/json" \
  -d '{"title":"","author":"Автор","pages":100}'
```

Ожидаемый ответ: 400 Bad Request с кодом `validation`.

### 6. Проверка валидации — отрицательное число страниц
```
bash
curl -X POST http://localhost:5000/api/books \
  -H "Content-Type: application/json" \
  -d '{"title":"Книга","author":"Автор","pages":-1}'
```

Ожидаемый ответ: 400 Bad Request.

### 7. Проверка NotFound — книга не найдена
```
bash
curl http://localhost:5000/api/books/00000000-0000-0000-0000-000000000000
```

Ожидаемый ответ: 404 Not Found.

### 8. Проверка RequestId
```
bash
curl -H "X-Request-Id: my-custom-id" http://localhost:5000/api/books
```

Ожидаемый ответ: заголовок `X-Request-Id: my-custom-id` в ответе.

---

## Почему это аккуратный каркас, а не случайный набор функций

### Архитектурная идея

Этот проект демонстрирует **слоёную архитектуру** на основе **конвейера обработки запросов (middleware pipeline)** — стандартного паттерна в ASP.NET Core.

#### 1. Чёткое разделение ответственности (Separation of Concerns)

Каждый компонент делает ровно одну вещь:

| Компонент | Ответственность |
|-----------|-----------------|
| `RequestIdMiddleware` | Генерирует и привязывает ID запроса |
| `ErrorHandlingMiddleware` | Перехватывает исключения, формирует единый формат ошибок |
| `TimingAndLogMiddleware` | Замеряет время, логирует результат |
| `IBookRepository` | Абстракция над хранилищем данных |
| `DomainException` | Иерархия типизированных исключений |

Это не набор несвязанных функций, а **система компонентов с явными контрактами**.

#### 2. Конвейер (Pipeline) вместо спагетти-кода

Порядок middleware в `Program.cs`:

```csharp
app.UseMiddleware<RequestIdMiddleware>();      // 1. Добавить ID
app.UseMiddleware<ErrorHandlingMiddleware>();   // 2. Перехватить ошибки
app.UseMiddleware<TimingAndLogMiddleware>();   // 3. Замерить и логировать
```

Каждый следующий компонент «оборачивает» предыдущий. Это похоже на **декоратор** — паттерн, который легко понять, глядя на код: каждый middleware знает только о соседях.

#### 3. Централизованная обработка ошибок

Все исключения предметной области наследуются от `DomainException`:

```
DomainException (базовый класс)
├── NotFoundException    → 404
└── ValidationException  → 400
```

`ErrorHandlingMiddleware` перехватывает **все** такие исключения и преобразует их в единый формат ответа:

```
json
{
  "code": "not_found",
  "message": "Книга не найдена",
  "requestId": "a1b2c3d4..."
}
```

Не нужно писать `try-catch` в каждом endpoint — ошибки обрабатываются **один раз, в одном месте**.

#### 4. RequestId — сквозная трассировка

`RequestId` — это статический класс, который:
- Читает заголовок `X-Request-Id` (если передан клиентом)
- Или генерирует новый GUID
- Сохраняет в `HttpContext.Items`
- Возвращает в ответе через заголовок

Благодаря этому:
- Клиент может передать свой ID и отслеживать запросы
- Логи содержат `requestId`, что позволяет связать логи между middleware
- Даже если ошибка происходит в `ErrorHandlingMiddleware`, ID запроса уже существует

Это простая, но эффективная реализация **распределённой трассировки**.

#### 5. Dependency Injection и тестируемость

Все зависимости регистрируются в DI-контейнере:

```
csharp
builder.Services.AddSingleton<IBookRepository, InMemoryBookRepository>();
```

Endpoints получают зависимости через параметры лямбд:

```
csharp
app.MapGet("/api/books", (IBookRepository repo, ...) => { ... });
```

Это позволяет:
- Легко подменить реализацию (например, для юнит-тестов)
- Не создавать объекты вручную через `new`

#### 6. Minimal APIs без лишних абстракций

Вместо контроллеров используются минимальные API:

```
csharp
app.MapGet("/api/books", (...) => { ... });
app.MapPost("/api/books", (...) => { ... });
```

Это:
- Компактнее, чем MVC-контроллеры
- Прямо показывает маршруты в коде
- Идеально для микросервисов

---

### Вывод

Архитектура проекта — это не случайный набор функций, а **намеренно выстроенная система**:

1. **Middleware pipeline** обеспечивает предсказуемый поток обработки
2. **Иерархия исключений** даёт типизированные ошибки с кодами
3. **RequestId** обеспечивает трассируемость
4. **DI** делает код тестируемым
5. **Единый формат ответов** позволяет клиентам ожидать конкретную структуру

Это именно тот каркас, на котором можно строить более сложные приложения — он следует конвенциям ASP.NET Core и принципам чистой архитектуры.
