using System.Net.Http.Json;

namespace Biblioteca.Tests;

public sealed class SummaryTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record Id(int id);
    private sealed record Late(string BookTitle, int DaysLate);
    private sealed record Summary(int Titles, int Copies, int Available, int Loaned, Late[] Late);

    private static async Task<int> IdOf(Task<HttpResponseMessage> call)
    {
        var res = await call;
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<Id>())!.id;
    }

    [Fact]
    public async Task Summary_counts_titles_copies_available_loaned_and_late()
    {
        var c = await factory.CreateLoggedClientAsync();
        Task<int> Book(string title, int copies) =>
            IdOf(c.PostAsJsonAsync("/api/books", new { title, author = "Autor", genre = "Romance", copies }));
        var a = await Book("A", 3);
        var b = await Book("B", 2);
        var gone = await Book("Arquivado", 9);
        (await c.DeleteAsync($"/api/books/{gone}")).EnsureSuccessStatusCode();
        var reader = await IdOf(c.PostAsJsonAsync("/api/readers", new { name = "Ana", type = "teacher" }));
        await IdOf(c.PostAsJsonAsync("/api/loans", new { bookId = a, readerId = reader, dueOn = "2026-12-08" }));
        await IdOf(c.PostAsJsonAsync("/api/loans", new { bookId = b, readerId = reader, dueOn = "2026-12-21" }));
        factory.Clock.Advance(TimeSpan.FromDays(3));
        c = await factory.LoginAsync();

        var summary = (await c.GetFromJsonAsync<Summary>("/api/summary"))!;

        Assert.Equal((2, 5, 3, 2), (summary.Titles, summary.Copies, summary.Available, summary.Loaned));
        Assert.Equal(new Late("A", 2), Assert.Single(summary.Late));
    }

    public void Dispose() => factory.Dispose();
}
