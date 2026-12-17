using System.Net;
using System.Net.Http.Json;

namespace Biblioteca.Tests;

public sealed class LoanTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record Id(int id);
    private sealed record BookDto(int Id, int Copies, int Available);
    private sealed record LoanDto(int Id, string BookTitle, string ReaderName, DateOnly LoanedOn,
        DateOnly DueOn, DateOnly? ReturnedOn, int DaysLate);
    private sealed record Error(string error);

    private static readonly DateOnly Today = new(2026, 12, 7);

    private static async Task<int> IdOf(Task<HttpResponseMessage> call)
    {
        var res = await call;
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<Id>())!.id;
    }

    private static Task<int> Book(HttpClient c, int copies = 1, string title = "Vidas Secas") =>
        IdOf(c.PostAsJsonAsync("/api/books", new { title, author = "Autor", genre = "Romance", copies }));

    private static Task<int> Reader(HttpClient c, string name = "Ana Souza") =>
        IdOf(c.PostAsJsonAsync("/api/readers", new { name, type = "teacher" }));

    private static Task<HttpResponseMessage> Lend(HttpClient c, int bookId, int readerId, DateOnly? due = null) =>
        c.PostAsJsonAsync("/api/loans", new { bookId, readerId, dueOn = due ?? Today.AddDays(14) });

    private static Task<HttpResponseMessage> Post(HttpClient c, string url) => c.PostAsync(url, null);

    private static async Task<BookDto> TheBook(HttpClient c) =>
        Assert.Single((await c.GetFromJsonAsync<BookDto[]>("/api/books"))!);

    private static async Task<LoanDto[]> Loans(HttpClient c, string query = "") =>
        (await c.GetFromJsonAsync<LoanDto[]>($"/api/loans{query}"))!;

    [Fact]
    public async Task Lending_reduces_available()
    {
        var c = await factory.CreateLoggedClientAsync();

        await IdOf(Lend(c, await Book(c, 3), await Reader(c)));

        Assert.Equal(2, (await TheBook(c)).Available);
        var loan = Assert.Single(await Loans(c, "?status=open"));
        Assert.Equal(("Vidas Secas", "Ana Souza", Today), (loan.BookTitle, loan.ReaderName, loan.LoanedOn));
    }

    [Fact]
    public async Task Cannot_lend_when_none_available()
    {
        var c = await factory.CreateLoggedClientAsync();
        var book = await Book(c);
        await IdOf(Lend(c, book, await Reader(c)));

        var res = await Lend(c, book, await Reader(c, "Lia"));

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("Todos os exemplares estão emprestados.", (await res.Content.ReadFromJsonAsync<Error>())!.error);
        Assert.Empty((await c.GetFromJsonAsync<BookDto[]>("/api/books?filter=available"))!);
        Assert.Single((await c.GetFromJsonAsync<BookDto[]>("/api/books?filter=out"))!);
    }

    [Fact]
    public async Task Two_simultaneous_requests_for_last_copy_create_one_loan()
    {
        var c = await factory.CreateLoggedClientAsync();
        var book = await Book(c);
        var reader = await Reader(c);

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Lend(c, book, reader)));

        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(9, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await Loans(c, "?status=open"));
    }

    [Fact]
    public async Task Due_date_before_today_is_rejected()
    {
        var c = await factory.CreateLoggedClientAsync();

        var res = await Lend(c, await Book(c), await Reader(c), Today.AddDays(-1));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Empty(await Loans(c));
    }

    [Fact]
    public async Task Unknown_book_or_reader_is_not_found()
    {
        var c = await factory.CreateLoggedClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await Lend(c, 99, await Reader(c))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Lend(c, await Book(c), 99)).StatusCode);
    }

    [Fact]
    public async Task Late_only_after_due_date()
    {
        var c = await factory.CreateLoggedClientAsync();
        await IdOf(Lend(c, await Book(c), await Reader(c)));

        factory.Clock.Advance(TimeSpan.FromDays(14));
        c = await factory.LoginAsync();
        Assert.Equal(0, Assert.Single(await Loans(c)).DaysLate);
        Assert.Empty(await Loans(c, "?status=late"));

        factory.Clock.Advance(TimeSpan.FromDays(9));
        c = await factory.LoginAsync();
        Assert.Equal(9, Assert.Single(await Loans(c, "?status=late")).DaysLate);
    }

    [Fact]
    public async Task Return_twice_is_rejected()
    {
        var c = await factory.CreateLoggedClientAsync();
        var loan = await IdOf(Lend(c, await Book(c), await Reader(c)));

        (await Post(c, $"/api/loans/{loan}/return")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Conflict, (await Post(c, $"/api/loans/{loan}/return")).StatusCode);
        Assert.Equal(1, (await TheBook(c)).Available);
        Assert.Equal(Today, Assert.Single(await Loans(c, "?status=returned")).ReturnedOn);
    }

    [Fact]
    public async Task Undo_return_reopens_the_loan()
    {
        var c = await factory.CreateLoggedClientAsync();
        var loan = await IdOf(Lend(c, await Book(c), await Reader(c)));
        await Post(c, $"/api/loans/{loan}/return");

        (await Post(c, $"/api/loans/{loan}/undo-return")).EnsureSuccessStatusCode();

        Assert.Single(await Loans(c, "?status=open"));
    }

    [Fact]
    public async Task Undo_return_fails_if_copy_was_lent_again()
    {
        var c = await factory.CreateLoggedClientAsync();
        var book = await Book(c);
        var loan = await IdOf(Lend(c, book, await Reader(c)));
        await Post(c, $"/api/loans/{loan}/return");
        await IdOf(Lend(c, book, await Reader(c, "Lia")));

        Assert.Equal(HttpStatusCode.Conflict, (await Post(c, $"/api/loans/{loan}/undo-return")).StatusCode);
    }

    [Fact]
    public async Task Only_a_loan_made_today_can_be_undone()
    {
        var c = await factory.CreateLoggedClientAsync();
        var reader = await Reader(c);
        var book = await Book(c, 2);
        var old = await IdOf(Lend(c, book, reader));
        factory.Clock.Advance(TimeSpan.FromDays(1));
        c = await factory.LoginAsync();
        var fresh = await IdOf(Lend(c, book, reader));

        Assert.Equal(HttpStatusCode.Conflict, (await c.DeleteAsync($"/api/loans/{old}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.DeleteAsync($"/api/loans/{fresh}")).StatusCode);
        Assert.Single(await Loans(c));
    }

    [Fact]
    public async Task Search_and_history_filters()
    {
        var c = await factory.CreateLoggedClientAsync();
        var ana = await Reader(c, "Ana Souza");
        var joao = await Reader(c, "João Reis");
        var vidas = await Book(c, 2);
        var principe = await Book(c, 2, "O Pequeno Príncipe");
        await IdOf(Lend(c, vidas, ana));
        await IdOf(Lend(c, principe, joao));

        Assert.Equal("João Reis", Assert.Single(await Loans(c, "?q=PRINCIPE")).ReaderName);
        Assert.Equal("Vidas Secas", Assert.Single(await Loans(c, "?q=souza")).BookTitle);
        Assert.Single(await Loans(c, $"?bookId={vidas}"));
        Assert.Single(await Loans(c, $"?readerId={joao}"));
    }

    [Fact]
    public async Task Cannot_set_copies_below_open_loans()
    {
        var c = await factory.CreateLoggedClientAsync();
        var book = await Book(c, 2);
        await IdOf(Lend(c, book, await Reader(c)));
        await IdOf(Lend(c, book, await Reader(c, "Lia")));

        var res = await c.PutAsJsonAsync($"/api/books/{book}",
            new { title = "Vidas Secas", author = "Autor", genre = "Romance", copies = 1 });

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal(2, (await TheBook(c)).Copies);
    }

    [Fact]
    public async Task Cannot_archive_book_or_reader_with_open_loan()
    {
        var c = await factory.CreateLoggedClientAsync();
        var book = await Book(c);
        var reader = await Reader(c);
        var loan = await IdOf(Lend(c, book, reader));

        Assert.Equal(HttpStatusCode.Conflict, (await c.DeleteAsync($"/api/books/{book}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await c.DeleteAsync($"/api/readers/{reader}")).StatusCode);

        await Post(c, $"/api/loans/{loan}/return");
        Assert.Equal(HttpStatusCode.OK, (await c.DeleteAsync($"/api/books/{book}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.DeleteAsync($"/api/readers/{reader}")).StatusCode);
        Assert.Equal("Vidas Secas", Assert.Single(await Loans(c)).BookTitle);
    }

    public void Dispose() => factory.Dispose();
}
