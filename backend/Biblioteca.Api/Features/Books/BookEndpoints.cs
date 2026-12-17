using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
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

    // Até existirem os empréstimos, todos os exemplares estão na estante.
    private static BookDto ToDto(Book b) => new(b.Id, b.Title, b.Author, b.Genre, b.Copies, b.Copies);

    private static async Task<IResult> List(AppDbContext db, string? q, string? filter)
    {
        var term = TextNormalizer.Normalize(q ?? "");
        var found = await db.Books.AsNoTracking()
            .Where(b => !b.Archived && b.SearchText.Contains(term))
            .OrderBy(b => b.SearchText)
            .ToListAsync();

        var dtos = found.Select(ToDto);
        dtos = filter switch
        {
            "available" => dtos.Where(b => b.Available > 0),
            "out" => dtos.Where(b => b.Available == 0),
            _ => dtos
        };
        return Results.Ok(dtos);
    }

    private static async Task<IResult> Create(BookInput body, AppDbContext db)
    {
        var book = new Book();
        if (Fill(book, body) is { } problem) return ApiError.BadRequest(problem);
        if (await Exists(db, book)) return ApiError.Conflict(Duplicate);

        db.Books.Add(book);
        await db.SaveChangesAsync();
        return Results.Ok(ToDto(book));
    }

    private static async Task<IResult> Update(int id, BookInput body, AppDbContext db)
    {
        var book = await db.Books.FirstOrDefaultAsync(b => b.Id == id && !b.Archived);
        if (book is null) return ApiError.NotFound(Missing);
        if (Fill(book, body) is { } problem) return ApiError.BadRequest(problem);
        if (await Exists(db, book)) return ApiError.Conflict(Duplicate);

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(book));
    }

    private static async Task<IResult> Archive(int id, AppDbContext db)
    {
        var book = await db.Books.FirstOrDefaultAsync(b => b.Id == id && !b.Archived);
        if (book is null) return ApiError.NotFound(Missing);

        book.Archived = true;
        await db.SaveChangesAsync();
        return Results.Ok();
    }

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
