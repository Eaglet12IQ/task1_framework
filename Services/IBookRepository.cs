using Pr1.MinWebService.Domain;

namespace Pr1.MinWebService.Services;

// Интерфейс репозитория для работы с книгами
public interface IBookRepository
{
    IReadOnlyCollection<Book> GetAll();

    Book? GetById(Guid id);

    Book Create(string title, string author, int pages);
}
