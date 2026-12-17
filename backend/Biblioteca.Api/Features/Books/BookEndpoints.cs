using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Biblioteca.Api.Features.Audit;
using Biblioteca.Api.Features.Loans;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Features.Books;

public record BookInput(string? Title, string? Author, string? Genre, int? Copies);
public record BookDto(int Id, string Title, string Author, string Genre, int Copies, int Available);

/// <summary>Rotas do acervo: listar, cadastrar, alterar e arquivar.</summary>
public static class BookEndpoints
{
    private const string Duplicate = "Esse livro já está cadastrado. Altere a quantidade.";
    private const string Missing = "Livro não encontrado. Atualize a tela.";

    public static void MapBooks(this RouteGroupBuilder api)
    {
        var books = api.MapGroup("/books");
        books.MapGet("", List);
        books.MapPost("", Create);
        books.MapPut("/{id:int}", Update);
        books.MapDelete("/{id:int}", Archive);
    }

    private static BookDto ToDto(Book b, int lent) => new(b.Id, b.Title, b.Author, b.Genre, b.Copies, b.Copies - lent);

    private static Task<int> Lent(AppDbContext db, int bookId) =>
        db.Loans.CountAsync(l => l.BookId == bookId && l.ReturnedOn == null);

    private static async Task<IResult> List(AppDbContext db, string? q, string? filter)
    {
        var term = TextNormalizer.Normalize(q ?? "");
        var found = await db.Books.AsNoTracking()
            .Where(b => !b.Archived && b.SearchText.Contains(term))
            .OrderBy(b => b.SearchText)
            .ToListAsync();

        var lent = await db.Loans.Where(l => l.ReturnedOn == null)
            .GroupBy(l => l.BookId).ToDictionaryAsync(g => g.Key, g => g.Count());
        var dtos = found.Select(b => ToDto(b, lent.GetValueOrDefault(b.Id)));
        dtos = filter switch
        {
            "available" => dtos.Where(b => b.Available > 0),
            "out" => dtos.Where(b => b.Available == 0),
            _ => dtos
        };
        return Results.Ok(dtos);
    }

    private static Task<IResult> Create(BookInput body, AppDbContext db, LoanService loans) => loans.Locked(async () =>
    {
        var book = new Book();
        if (Fill(book, body) is { } problem) return ApiError.BadRequest(problem);
        if (await Exists(db, book)) return ApiError.Conflict(Duplicate);

        db.Books.Add(book);
        await db.SaveChangesAsync();
        return Results.Ok(ToDto(book, await Lent(db, book.Id)));
    });

    private static Task<IResult> Update(int id, BookInput body, AppDbContext db, LoanService loans) => loans.Locked(async () =>
    {
        var book = await db.Books.FirstOrDefaultAsync(b => b.Id == id && !b.Archived);
        if (book is null) return ApiError.NotFound(Missing);
        if (Fill(book, body) is { } problem) return ApiError.BadRequest(problem);
        if (await Exists(db, book)) return ApiError.Conflict(Duplicate);
        if (await Lent(db, id) > book.Copies)
            return ApiError.Conflict("Há mais exemplares emprestados do que essa quantidade. Receba as devoluções primeiro.");

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(book, await Lent(db, book.Id)));
    });

    private static Task<IResult> Archive(int id, AppDbContext db, LoanService loans, IAuditService audit) => loans.Locked(async () =>
    {
        var book = await db.Books.FirstOrDefaultAsync(b => b.Id == id && !b.Archived);
        if (book is null) return ApiError.NotFound(Missing);

        if (await Lent(db, id) > 0) return ApiError.Conflict("Esse livro está emprestado. Receba a devolução antes de arquivar.");

        book.Archived = true;
        await db.SaveChangesAsync();
        await audit.Record("archive-book", book.Title);
        return Results.Ok();
    });

    /// <summary>Copia os dados para o livro. Devolve a frase do problema, ou null se estiver tudo certo.</summary>
    private static string? Fill(Book book, BookInput input)
    {
        var title = input.Title?.Trim() ?? "";
        var author = input.Author?.Trim() ?? "";
        var genre = input.Genre?.Trim() ?? "";

        if (title.Length is 0 or > 200) return "Informe o título, com até 200 letras.";
        if (author.Length is 0 or > 120) return "Informe o autor, com até 120 letras.";
        if (genre.Length is 0 or > 60) return "Informe o gênero, com até 60 letras.";
        if (input.Copies is not (>= 1 and <= 999)) return "A quantidade de exemplares vai de 1 a 999.";

        book.Title = title;
        book.Author = author;
        book.Genre = genre;
        book.Copies = input.Copies.Value;
        book.SearchText = string.Join('\n',
            TextNormalizer.Normalize(title), TextNormalizer.Normalize(author), TextNormalizer.Normalize(genre));
        return null;
    }

    /// <summary>Já há outro livro, não arquivado, com o mesmo título e autor?</summary>
    private static Task<bool> Exists(AppDbContext db, Book book)
    {
        var start = string.Join('\n',
            TextNormalizer.Normalize(book.Title), TextNormalizer.Normalize(book.Author), "");
        return db.Books.AnyAsync(b => !b.Archived && b.Id != book.Id && b.SearchText.StartsWith(start));
    }
}
