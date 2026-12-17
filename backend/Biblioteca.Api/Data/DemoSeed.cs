using Biblioteca.Api.Common;
using Biblioteca.Api.Features.Books;
using Biblioteca.Api.Features.Loans;
using Biblioteca.Api.Features.Readers;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Data;

/// <summary>Dados inventados para demonstrar o sistema. Nunca toca num banco que já tem algo.</summary>
public static class DemoSeed
{
    public static async Task Run(AppDbContext db, DateOnly today)
    {
        if (await db.Books.AnyAsync() || await db.Readers.AnyAsync()) return;

        static Book Book(string title, string author, string genre, int copies) => new()
        {
            Title = title, Author = author, Genre = genre, Copies = copies,
            SearchText = string.Join('\n',
                TextNormalizer.Normalize(title), TextNormalizer.Normalize(author), TextNormalizer.Normalize(genre))
        };
        static Reader Reader(string name, ReaderType type, string? className = null) => new()
        {
            Name = name, Type = type, ClassName = className, SearchText = TextNormalizer.Normalize(name)
        };

        var casmurro = Book("Dom Casmurro", "Machado de Assis", "Romance", 3);
        var principe = Book("O Pequeno Príncipe", "Antoine de Saint-Exupéry", "Infantil", 4);
        var capitaes = Book("Capitães da Areia", "Jorge Amado", "Romance", 1);
        var bolsa = Book("A Bolsa Amarela", "Lygia Bojunga", "Infantil", 2);
        var vidas = Book("Vidas Secas", "Graciliano Ramos", "Romance", 2);
        var ana = Reader("Ana Souza", ReaderType.Student, "9º A");
        var joao = Reader("João Reis", ReaderType.Student, "5º B");
        var pedro = Reader("Pedro Lima", ReaderType.Student, "7º B");
        var rita = Reader("Rita Alves", ReaderType.Teacher);

        Loan Loan(Book book, Reader reader, int daysAgo, int? returnedDaysAgo = null) => new()
        {
            Book = book, Reader = reader,
            LoanedOn = today.AddDays(-daysAgo), DueOn = today.AddDays(14 - daysAgo),
            ReturnedOn = returnedDaysAgo is { } days ? today.AddDays(-days) : null
        };

        db.AddRange(casmurro, principe, capitaes, bolsa, vidas, ana, joao, pedro, rita);
        db.AddRange(Loan(casmurro, ana, 3), Loan(principe, joao, 1), Loan(capitaes, pedro, 23),
            Loan(casmurro, rita, 25, 17));
        await db.SaveChangesAsync();
    }
}
