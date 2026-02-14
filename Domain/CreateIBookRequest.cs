namespace Pr1.MinWebService.Domain;

public sealed record CreateBookRequest(string Title, string Author, int Pages);