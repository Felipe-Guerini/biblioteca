using Biblioteca.Api.Features.Books;
using Biblioteca.Api.Features.Readers;

namespace Biblioteca.Api.Features.Loans;

public sealed class Loan
{
    public int Id { get; set; }
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;
    public int ReaderId { get; set; }
    public Reader Reader { get; set; } = null!;
    public DateOnly LoanedOn { get; set; }
    public DateOnly DueOn { get; set; }
    public DateOnly? ReturnedOn { get; set; }
}
