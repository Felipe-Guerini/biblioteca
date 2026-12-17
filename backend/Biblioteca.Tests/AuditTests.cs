using System.Net;
using System.Net.Http.Json;

namespace Biblioteca.Tests;

public sealed class AuditTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record Id(int id);
    private sealed record Entry(string User, string Action, string Detail);

    private static async Task<int> IdOf(Task<HttpResponseMessage> call)
    {
        var res = await call;
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<Id>())!.id;
    }

    [Fact]
    public async Task Lend_return_undo_and_archive_are_audited()
    {
        var c = await factory.CreateLoggedClientAsync();
        var book = await IdOf(c.PostAsJsonAsync("/api/books",
            new { title = "Vidas Secas", author = "Graciliano", genre = "Romance", copies = 1 }));
        var reader = await IdOf(c.PostAsJsonAsync("/api/readers", new { name = "Ana", type = "teacher" }));
        Task<int> Lend() => IdOf(c.PostAsJsonAsync("/api/loans", new { bookId = book, readerId = reader, dueOn = "2026-12-21" }));

        (await c.DeleteAsync($"/api/loans/{await Lend()}")).EnsureSuccessStatusCode();
        var loan = await Lend();
        (await c.PostAsync($"/api/loans/{loan}/return", null)).EnsureSuccessStatusCode();
        (await c.PostAsync($"/api/loans/{loan}/undo-return", null)).EnsureSuccessStatusCode();
        (await c.PostAsync($"/api/loans/{loan}/return", null)).EnsureSuccessStatusCode();
        (await c.DeleteAsync($"/api/books/{book}")).EnsureSuccessStatusCode();
        (await c.DeleteAsync($"/api/readers/{reader}")).EnsureSuccessStatusCode();

        var entries = (await c.GetFromJsonAsync<Entry[]>("/api/audit"))!.Reverse().ToArray();

        Assert.Equal(
            ["lend", "undo-lend", "lend", "return", "undo-return", "return", "archive-book", "archive-reader"],
            entries.Select(e => e.Action));
        Assert.All(entries, e => Assert.Equal("maria", e.User));
        Assert.Equal("Vidas Secas, Ana", entries[0].Detail);
        Assert.Equal("Ana", entries[^1].Detail);
        Assert.Single((await c.GetFromJsonAsync<Entry[]>("/api/audit?limit=1"))!);
    }

    [Fact]
    public async Task Audit_requires_login()
    {
        var res = await factory.CreateClient().GetAsync("/api/audit");

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    public void Dispose() => factory.Dispose();
}
