using System.Net;
using System.Net.Http.Json;

namespace Biblioteca.Tests;

public sealed class ReaderTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record ReaderDto(int Id, string Name, string Type, string? ClassName);
    private sealed record Error(string error);

    private static Task<HttpResponseMessage> Add(HttpClient c, string name, string type = "student", string? className = "5º B") =>
        c.PostAsJsonAsync("/api/readers", new { name, type, className });

    private static async Task<ReaderDto[]> List(HttpClient c, string query = "") =>
        (await c.GetFromJsonAsync<ReaderDto[]>($"/api/readers{query}"))!;

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Student_without_class_is_rejected(string? className)
    {
        var client = await factory.CreateLoggedClientAsync();

        var res = await Add(client, "Ana", "student", className);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("Informe a turma do aluno.", (await res.Content.ReadFromJsonAsync<Error>())!.error);
    }

    [Fact]
    public async Task Teacher_without_class_is_accepted()
    {
        var client = await factory.CreateLoggedClientAsync();

        (await Add(client, "Rita", "teacher", "ignorada")).EnsureSuccessStatusCode();

        var reader = Assert.Single(await List(client));
        Assert.Equal(("Rita", "teacher", null), (reader.Name, reader.Type, reader.ClassName));
    }

    [Theory]
    [InlineData("", "student")]
    [InlineData("Ana", "director")]
    [InlineData("Ana", "7")]
    public async Task Rejects_blank_name_or_unknown_type(string name, string type)
    {
        var client = await factory.CreateLoggedClientAsync();

        var res = await Add(client, name, type);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Empty(await List(client));
    }

    [Fact]
    public async Task Search_ignores_accents()
    {
        var client = await factory.CreateLoggedClientAsync();
        await Add(client, "João Reis");
        await Add(client, "Lia Nunes");

        Assert.Equal("João Reis", Assert.Single(await List(client, "?q=JOAO")).Name);
    }

    [Fact]
    public async Task Edit_changes_the_reader()
    {
        var client = await factory.CreateLoggedClientAsync();
        await Add(client, "Ana Souza");
        var id = (await List(client))[0].Id;

        var res = await client.PutAsJsonAsync($"/api/readers/{id}", new { name = "Ana Souza", type = "staff" });

        res.EnsureSuccessStatusCode();
        Assert.Equal("staff", (await List(client))[0].Type);
    }

    [Fact]
    public async Task Archived_reader_leaves_the_list()
    {
        var client = await factory.CreateLoggedClientAsync();
        await Add(client, "Ana Souza");
        var id = (await List(client))[0].Id;

        (await client.DeleteAsync($"/api/readers/{id}")).EnsureSuccessStatusCode();

        Assert.Empty(await List(client));
    }

    public void Dispose() => factory.Dispose();
}
