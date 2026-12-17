using System.Net;
using System.Net.Http.Json;

namespace Biblioteca.Tests;

public sealed class BookTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record BookDto(int Id, string Title, string Author, string Genre, int Copies, int Available);
    private sealed record Error(string error);

    private static Task<HttpResponseMessage> Add(
        HttpClient c, string title, string author = "Autor", string genre = "Romance", int copies = 1) =>
        c.PostAsJsonAsync("/api/books", new { title, author, genre, copies });

    private static async Task<BookDto> Added(HttpResponseMessage res)
    {
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<BookDto>())!;
    }

    private static async Task<string[]> Titles(HttpClient c, string query = "") =>
        (await c.GetFromJsonAsync<BookDto[]>($"/api/books{query}"))!.Select(b => b.Title).ToArray();

    private static async Task<string> ErrorOf(HttpResponseMessage res) =>
        (await res.Content.ReadFromJsonAsync<Error>())!.error;

    [Fact]
    public async Task New_book_is_listed_with_all_copies_available()
    {
        var client = await factory.CreateLoggedClientAsync();

        await Added(await Add(client, "  Dom Casmurro ", "Machado de Assis", "Romance", 3));

        var book = Assert.Single((await client.GetFromJsonAsync<BookDto[]>("/api/books"))!);
        Assert.Equal(("Dom Casmurro", 3, 3), (book.Title, book.Copies, book.Available));
    }

    [Fact]
    public async Task Search_ignores_accents_case_and_spaces()
    {
        var client = await factory.CreateLoggedClientAsync();
        await Added(await Add(client, "O Pequeno Príncipe"));
        await Added(await Add(client, "Vidas Secas"));

        Assert.Equal(["O Pequeno Príncipe"], await Titles(client, "?q=%20%20PRINCIPE%20"));
        Assert.Equal(["O Pequeno Príncipe"], await Titles(client, "?q=pequeno%20%20%20principe"));
    }

    [Fact]
    public async Task Search_matches_author_and_genre()
    {
        var client = await factory.CreateLoggedClientAsync();
        await Added(await Add(client, "Vidas Secas", "Graciliano Ramos", "Romance"));
        await Added(await Add(client, "A Bolsa Amarela", "Lygia Bojunga", "Infantil"));

        Assert.Equal(["Vidas Secas"], await Titles(client, "?q=graciliano"));
        Assert.Equal(["A Bolsa Amarela"], await Titles(client, "?q=infantil"));
    }

    [Fact]
    public async Task List_is_sorted_by_title_ignoring_accents()
    {
        var client = await factory.CreateLoggedClientAsync();
        await Added(await Add(client, "Zoo"));
        await Added(await Add(client, "Água Viva"));
        await Added(await Add(client, "Bisa Bia"));

        Assert.Equal(["Água Viva", "Bisa Bia", "Zoo"], await Titles(client));
    }

    [Fact]
    public async Task Filter_separates_available_from_all_lent()
    {
        var client = await factory.CreateLoggedClientAsync();
        await Added(await Add(client, "Vidas Secas"));

        Assert.Equal(["Vidas Secas"], await Titles(client, "?filter=available"));
        Assert.Empty(await Titles(client, "?filter=out"));
    }

    [Theory]
    [InlineData("   ", "Autor", "Romance", 1)]
    [InlineData("Livro", "", "Romance", 1)]
    [InlineData("Livro", "Autor", " ", 1)]
    [InlineData("Livro", "Autor", "Romance", 0)]
    [InlineData("Livro", "Autor", "Romance", 1000)]
    public async Task Rejects_blank_title_and_copies_outside_1_to_999(
        string title, string author, string genre, int copies)
    {
        var client = await factory.CreateLoggedClientAsync();

        var res = await Add(client, title, author, genre, copies);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Empty(await Titles(client));
    }

    [Theory]
    [InlineData(201, 1, 1)]
    [InlineData(1, 121, 1)]
    [InlineData(1, 1, 61)]
    public async Task Rejects_fields_over_the_size_limit(int title, int author, int genre)
    {
        var client = await factory.CreateLoggedClientAsync();

        var res = await Add(client, new string('a', title), new string('b', author), new string('c', genre));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Rejects_duplicate_title_and_author()
    {
        var client = await factory.CreateLoggedClientAsync();
        await Added(await Add(client, "O Pequeno Príncipe", "Saint-Exupéry"));

        var res = await Add(client, " o pequeno PRINCIPE ", "saint-exupery");

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("Esse livro já está cadastrado. Altere a quantidade.", await ErrorOf(res));
    }

    [Fact]
    public async Task Edit_changes_the_book_but_cannot_duplicate_another()
    {
        var client = await factory.CreateLoggedClientAsync();
        await Added(await Add(client, "Vidas Secas"));
        var book = await Added(await Add(client, "Dom Casmuro"));

        var fixedTitle = await client.PutAsJsonAsync($"/api/books/{book.Id}",
            new { title = "Dom Casmurro", author = "Autor", genre = "Romance", copies = 4 });
        var duplicate = await client.PutAsJsonAsync($"/api/books/{book.Id}",
            new { title = "vidas secas", author = "autor", genre = "Romance", copies = 4 });

        Assert.Equal(4, (await Added(fixedTitle)).Copies);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(["Dom Casmurro", "Vidas Secas"], await Titles(client));
        Assert.Equal(["Dom Casmurro"], await Titles(client, "?q=casmurro"));
    }

    [Fact]
    public async Task Archived_book_leaves_the_list()
    {
        var client = await factory.CreateLoggedClientAsync();
        var book = await Added(await Add(client, "Vidas Secas"));

        var res = await client.DeleteAsync($"/api/books/{book.Id}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Empty(await Titles(client));
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/books/{book.Id}")).StatusCode);
    }

    public void Dispose() => factory.Dispose();
}
