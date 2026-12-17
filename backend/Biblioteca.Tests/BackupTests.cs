using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;

namespace Biblioteca.Tests;

public sealed class BackupTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record Backup(string Folder, string? LastBackupOn, string? Warning, string[] Files);
    private sealed record Book(string Title);

    private const string Failed = "Não foi possível fazer a cópia. Confira se o pendrive está conectado.";

    private string Folder => Path.Combine(factory.DataDir, "copias");

    private static async Task<Backup> Status(HttpClient c) => (await c.GetFromJsonAsync<Backup>("/api/backup"))!;

    private static Task<HttpResponseMessage> CopyNow(HttpClient c) => c.PostAsync("/api/backup", null);

    private static Task<HttpResponseMessage> Restore(HttpClient c, string fileName) =>
        c.PostAsJsonAsync("/api/backup/restore", new { fileName });

    private static async Task Add(HttpClient c, string title) =>
        (await c.PostAsJsonAsync("/api/books", new { title, author = "Autor", genre = "Romance", copies = 1 }))
        .EnsureSuccessStatusCode();

    private static async Task<string[]> Titles(HttpClient c) =>
        (await c.GetFromJsonAsync<Book[]>("/api/books"))!.Select(b => b.Title).ToArray();

    [Fact]
    public async Task Creates_one_copy_per_day()
    {
        // Ao abrir, o sistema já faz a cópia do dia.
        var c = await factory.CreateLoggedClientAsync();
        Assert.Equal(["biblioteca-2026-12-07.db"], (await Status(c)).Files);

        (await CopyNow(c)).EnsureSuccessStatusCode();

        var status = await Status(c);
        Assert.Single(status.Files);
        Assert.Equal("2026-12-07", status.LastBackupOn);
        Assert.Equal(Folder, status.Folder);
        Assert.Null(status.Warning);
    }

    [Fact]
    public async Task Keeps_only_30_newest()
    {
        var c = await factory.CreateLoggedClientAsync();
        for (var day = 1; day <= 35; day++)
            File.WriteAllText(Path.Combine(Folder, $"biblioteca-2026-01-{day:00}.db"), "x");
        File.WriteAllText(Path.Combine(Folder, "foto.jpg"), "x");

        (await CopyNow(c)).EnsureSuccessStatusCode();

        var files = (await Status(c)).Files;
        Assert.Equal(30, files.Length);
        Assert.Equal("biblioteca-2026-12-07.db", files[0]);
        Assert.DoesNotContain("biblioteca-2026-01-01.db", files);
        Assert.True(File.Exists(Path.Combine(Folder, "foto.jpg")));
    }

    [Fact]
    public async Task Missing_folder_sets_warning_and_app_still_starts()
    {
        Directory.CreateDirectory(factory.DataDir);
        var gone = Path.Combine(factory.DataDir, "pendrive-desconectado");
        File.WriteAllText(Path.Combine(factory.DataDir, "settings.json"),
            System.Text.Json.JsonSerializer.Serialize(new { backupFolder = gone }));

        var c = await factory.CreateLoggedClientAsync();

        var status = await Status(c);
        Assert.Equal(Failed, status.Warning);
        Assert.Null(status.LastBackupOn);
        Assert.Equal(HttpStatusCode.BadRequest, (await CopyNow(c)).StatusCode);
    }

    [Fact]
    public async Task Chosen_folder_is_used()
    {
        var c = await factory.CreateLoggedClientAsync();
        var other = Path.Combine(factory.DataDir, "outra");

        (await c.PutAsJsonAsync("/api/backup/folder", new { folder = other })).EnsureSuccessStatusCode();

        Assert.True(File.Exists(Path.Combine(other, "biblioteca-2026-12-07.db")));
        Assert.Equal(other, (await Status(c)).Folder);
    }

    [Theory]
    [InlineData("")]
    [InlineData("copias")]
    [InlineData("..\\fora")]
    public async Task Relative_folder_is_rejected(string folder)
    {
        var c = await factory.CreateLoggedClientAsync();

        var res = await c.PutAsJsonAsync("/api/backup/folder", new { folder });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(Folder, (await Status(c)).Folder);
    }

    [Fact]
    public async Task Restore_brings_back_previous_data()
    {
        var c = await factory.CreateLoggedClientAsync();
        await Add(c, "Antes");
        (await CopyNow(c)).EnsureSuccessStatusCode();
        await Add(c, "Depois");

        (await Restore(c, "biblioteca-2026-12-07.db")).EnsureSuccessStatusCode();

        Assert.Equal(["Antes"], await Titles(await factory.LoginAsync()));
        Assert.Single(Directory.GetFiles(Folder, "antes-de-restaurar-*.db"));
    }

    [Theory]
    [InlineData("isso não é um banco")]
    [InlineData(null)]
    public async Task Restore_rejects_a_file_that_is_not_a_library_database(string? text)
    {
        var c = await factory.CreateLoggedClientAsync();
        await Add(c, "Fica");
        var file = Path.Combine(Folder, "biblioteca-2026-01-01.db");
        if (text is null) Run(file, "CREATE TABLE Other(x)");
        else File.WriteAllText(file, text);

        var res = await Restore(c, "biblioteca-2026-01-01.db");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(["Fica"], await Titles(c));
    }

    [Fact]
    public async Task Restore_rejects_a_copy_with_hidden_commands()
    {
        var c = await factory.CreateLoggedClientAsync();
        (await CopyNow(c)).EnsureSuccessStatusCode();
        var file = Path.Combine(Folder, "biblioteca-2026-12-07.db");
        Run(file, "CREATE TRIGGER trap AFTER INSERT ON Books BEGIN DELETE FROM Readers; END");

        var res = await Restore(c, "biblioteca-2026-12-07.db");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Theory]
    [InlineData("..\\biblioteca.db")]
    [InlineData("../biblioteca.db")]
    [InlineData("C:\\Windows\\win.ini")]
    public async Task Restore_rejects_paths_outside_the_backup_folder(string name)
    {
        var c = await factory.CreateLoggedClientAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await Restore(c, name)).StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/backup")]
    [InlineData("POST", "/api/backup")]
    [InlineData("POST", "/api/backup/restore")]
    [InlineData("PUT", "/api/backup/folder")]
    public async Task Backup_requires_login(string method, string url)
    {
        var res = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url)
        {
            Content = JsonContent.Create(new { folder = "C:\\x", fileName = "x.db" })
        });

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    private static void Run(string file, string sql)
    {
        using var db = new SqliteConnection($"Data Source={file};Pooling=False");
        db.Open();
        var command = db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public void Dispose() => factory.Dispose();
}
