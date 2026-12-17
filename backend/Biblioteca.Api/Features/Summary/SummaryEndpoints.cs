using Biblioteca.Api.Data;
using Biblioteca.Api.Features.Loans;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Features.Summary;

/// <summary>Os números e os atrasados da tela inicial.</summary>
public static class SummaryEndpoints
{
    public static void MapSummary(this RouteGroupBuilder api) => api.MapGet("/summary", Get);

    private static async Task<IResult> Get(AppDbContext db, LoanService service)
    {
        var today = service.Today;
        var books = db.Books.Where(b => !b.Archived);
        var titles = await books.CountAsync();
        var copies = await books.SumAsync(b => b.Copies);
        // Livro arquivado nunca tem empréstimo em aberto, então não precisa filtrar aqui.
        var loaned = await db.Loans.CountAsync(l => l.ReturnedOn == null);
        var late = await db.Loans.AsNoTracking().Include(l => l.Book).Include(l => l.Reader)
            .Where(l => l.ReturnedOn == null && l.DueOn < today)
            .OrderBy(l => l.DueOn)
            .ToListAsync();

        return Results.Ok(new
        {
            titles,
            copies,
            available = copies - loaned,
            loaned,
            late = late.Select(l => LoanEndpoints.ToDto(l, today))
        });
    }
}
