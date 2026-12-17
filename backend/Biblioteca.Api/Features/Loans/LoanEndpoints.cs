using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Biblioteca.Api.Features.Audit;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Features.Loans;

public record LoanInput(int? BookId, int? ReaderId, DateOnly? DueOn);

public record LoanDto(
    int Id, int BookId, string BookTitle, string BookAuthor, int ReaderId, string ReaderName,
    DateOnly LoanedOn, DateOnly DueOn, DateOnly? ReturnedOn, int DaysLate);

/// <summary>Rotas de empréstimo e devolução.</summary>
public static class LoanEndpoints
{
    private const string Missing = "Empréstimo não encontrado. Atualize a tela.";

    public static void MapLoans(this RouteGroupBuilder api)
    {
        var loans = api.MapGroup("/loans");
        loans.MapGet("", List);
        loans.MapPost("", Lend);
        loans.MapPost("/{id:int}/return", Return);
        loans.MapPost("/{id:int}/undo-return", UndoReturn);
        loans.MapDelete("/{id:int}", UndoLend);
    }

    public static LoanDto ToDto(Loan l, DateOnly today) => new(
        l.Id, l.BookId, l.Book.Title, l.Book.Author, l.ReaderId, l.Reader.Name, l.LoanedOn, l.DueOn, l.ReturnedOn,
        l.ReturnedOn is null && today > l.DueOn ? today.DayNumber - l.DueOn.DayNumber : 0);

    private static IQueryable<Loan> WithNames(AppDbContext db) => db.Loans.Include(l => l.Book).Include(l => l.Reader);

    private static async Task<IResult> List(
        AppDbContext db, LoanService service, string? status, string? q, int? bookId, int? readerId)
    {
        var today = service.Today;
        var query = WithNames(db).AsNoTracking();

        query = status switch
        {
            "open" => query.Where(l => l.ReturnedOn == null).OrderBy(l => l.DueOn),
            "late" => query.Where(l => l.ReturnedOn == null && l.DueOn < today).OrderBy(l => l.DueOn),
            "returned" => query.Where(l => l.ReturnedOn != null).OrderByDescending(l => l.ReturnedOn),
            _ => query.OrderByDescending(l => l.Id)
        };
        if (bookId is not null) query = query.Where(l => l.BookId == bookId);
        if (readerId is not null) query = query.Where(l => l.ReaderId == readerId);
        var term = TextNormalizer.Normalize(q ?? "");
        if (term.Length > 0)
            query = query.Where(l => l.Book.SearchText.Contains(term) || l.Reader.SearchText.Contains(term));

        return Results.Ok((await query.ToListAsync()).Select(l => ToDto(l, today)));
    }

    private static Task<IResult> Lend(LoanInput body, AppDbContext db, LoanService service, IAuditService audit) => service.Locked(async () =>
    {
        var today = service.Today;
        if (body.DueOn is not { } due || due < today || due > today.AddYears(1))
            return ApiError.BadRequest("Escolha o dia da devolução: de hoje até daqui a um ano.");

        var book = await db.Books.FirstOrDefaultAsync(b => b.Id == body.BookId && !b.Archived);
        if (book is null) return ApiError.NotFound("Livro não encontrado. Atualize a tela.");
        var reader = await db.Readers.FirstOrDefaultAsync(r => r.Id == body.ReaderId && !r.Archived);
        if (reader is null) return ApiError.NotFound("Leitor não encontrado. Atualize a tela.");
        if (await OpenLoans(db, book.Id) >= book.Copies) return ApiError.Conflict("Todos os exemplares estão emprestados.");

        var loan = new Loan { Book = book, Reader = reader, LoanedOn = today, DueOn = due };
        db.Loans.Add(loan);
        await db.SaveChangesAsync();
        await audit.Record("lend", $"{loan.Book.Title}, {loan.Reader.Name}");
        return Results.Ok(ToDto(loan, today));
    });

    private static Task<IResult> Return(int id, AppDbContext db, LoanService service, IAuditService audit) => service.Locked(async () =>
    {
        var loan = await WithNames(db).FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return ApiError.NotFound(Missing);
        if (loan.ReturnedOn is not null) return ApiError.Conflict("Esse livro já foi devolvido.");

        loan.ReturnedOn = service.Today;
        await db.SaveChangesAsync();
        await audit.Record("return", $"{loan.Book.Title}, {loan.Reader.Name}");
        return Results.Ok(ToDto(loan, service.Today));
    });

    private static Task<IResult> UndoReturn(int id, AppDbContext db, LoanService service, IAuditService audit) => service.Locked(async () =>
    {
        var loan = await WithNames(db).FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return ApiError.NotFound(Missing);
        if (loan.ReturnedOn is null) return ApiError.Conflict("Esse livro ainda não foi devolvido.");
        if (loan.Book.Archived || loan.Reader.Archived || await OpenLoans(db, loan.BookId) >= loan.Book.Copies)
            return ApiError.Conflict("Não dá mais para desfazer: o exemplar já não está livre.");

        loan.ReturnedOn = null;
        await db.SaveChangesAsync();
        await audit.Record("undo-return", $"{loan.Book.Title}, {loan.Reader.Name}");
        return Results.Ok(ToDto(loan, service.Today));
    });

    private static Task<IResult> UndoLend(int id, AppDbContext db, LoanService service, IAuditService audit) => service.Locked(async () =>
    {
        var loan = await WithNames(db).FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return ApiError.NotFound(Missing);
        if (loan.ReturnedOn is not null || loan.LoanedOn != service.Today)
            return ApiError.Conflict("Só dá para desfazer um empréstimo de hoje que ainda não voltou.");

        db.Loans.Remove(loan);
        await db.SaveChangesAsync();
        await audit.Record("undo-lend", $"{loan.Book.Title}, {loan.Reader.Name}");
        return Results.Ok();
    });

    private static Task<int> OpenLoans(AppDbContext db, int bookId) =>
        db.Loans.CountAsync(l => l.BookId == bookId && l.ReturnedOn == null);
}
