using Microsoft.AspNetCore.Http.Json;
using System.Text.Json.Serialization;
using Pr1.MinWebService.Domain;
using Pr1.MinWebService.Errors;
using Pr1.MinWebService.Middlewares;
using Pr1.MinWebService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer(); // для минимальных API
builder.Services.AddSwaggerGen(); // генератор документации Swagger

// Настройка сериализации, чтобы ответы были компактнее
builder.Services.Configure<JsonOptions>(options =>
{
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

builder.Services.AddSingleton<IBookRepository, InMemoryBookRepository>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Mini Library API v1");
    c.RoutePrefix = string.Empty;
});

// Конвейер обработки запросов
app.UseMiddleware<RequestIdMiddleware>();
app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseMiddleware<TimingAndLogMiddleware>();

// Точка доступа для чтения списка
app.MapGet("/api/books", (
    IBookRepository repo,
    string? author,
    int? minPages,
    int? maxPages,
    string? sortBy
) =>
{
    var books = repo.GetAll().AsQueryable();

    // Фильтрация
    if (!string.IsNullOrWhiteSpace(author))
        books = books.Where(b => b.Author.Contains(author, StringComparison.OrdinalIgnoreCase));

    if (minPages.HasValue)
        books = books.Where(b => b.Pages >= minPages.Value);

    if (maxPages.HasValue)
        books = books.Where(b => b.Pages <= maxPages.Value);

    // Сортировка
    books = sortBy?.ToLower() switch
    {
        "title" => books.OrderBy(b => b.Title),
        "author" => books.OrderBy(b => b.Author),
        "pages" => books.OrderBy(b => b.Pages),
        _ => books.OrderBy(b => b.Title)
    };

    return Results.Ok(books.ToList());
});

// Точка доступа для чтения по идентификатору
app.MapGet("/api/books/{id:guid}", (Guid id, IBookRepository repo) =>
{
    var book = repo.GetById(id);
    if (book is null)
        throw new NotFoundException("Книга не найдена");

    return Results.Ok(book);
});

// Точка доступа для создания
app.MapPost("/api/books", (HttpContext ctx, CreateBookRequest request, IBookRepository repo) =>
{
    if (request.Title.Length > 200)
        throw new ValidationException("Название слишком длинное");

    if (request.Author.Length > 100)
        throw new ValidationException("Имя автора слишком длинное");

    if (string.IsNullOrWhiteSpace(request.Title))
        throw new ValidationException("Поле Title не должно быть пустым");

    if (string.IsNullOrWhiteSpace(request.Author))
        throw new ValidationException("Поле Author не должно быть пустым");

    if (request.Pages <= 0)
        throw new ValidationException("Поле Pages должно быть положительным числом");

    var created = repo.Create(request.Title.Trim(), request.Author.Trim(), request.Pages);

    var location = $"/api/books/{created.Id}";
    ctx.Response.Headers.Location = location;

    return Results.Created(location, created);
});

app.Run();

// Нужен для проекта с испытаниями
public partial class Program { }
