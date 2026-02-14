using System.Collections.Concurrent;
using Pr1.MinWebService.Domain;
using Pr1.MinWebService.Errors;

namespace Pr1.MinWebService.Services;

/// <summary>
/// Простое хранилище книг в памяти процесса.
/// </summary>
public sealed class InMemoryBookRepository : IBookRepository
{
    private readonly ConcurrentDictionary<Guid, Book> _books = new();

    private readonly object _lock = new();

    public IReadOnlyCollection<Book> GetAll()
        => _books.Values
                 .OrderBy(x => x.Title, StringComparer.OrdinalIgnoreCase)
                 .ToArray();

    public Book? GetById(Guid id)
        => _books.TryGetValue(id, out var book) ? book : null;

    public Book Create(string title, string author, int pages)
    {
        lock (_lock)
        {
            // пример защиты от дублей
            var exists = _books.Values.Any(b =>
                b.Title.Equals(title, StringComparison.OrdinalIgnoreCase)
                && b.Author.Equals(author, StringComparison.OrdinalIgnoreCase));

            if (exists)
                throw new ValidationException("Такая книга уже существует");

            var id = Guid.NewGuid();
            var book = new Book(id, title, author, pages);

            _books[id] = book;
            return book;
        }
    }
}
