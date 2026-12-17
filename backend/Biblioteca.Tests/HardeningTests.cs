using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Biblioteca.Tests;

/// <summary>Falhas achadas na revisão: cópias, restauração, sessão e entradas estranhas.</summary>
public sealed class HardeningTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record Status(bool setupNeeded, string? userName);
    private sealed record Backup(string? Warning, string[] Files);
    private sealed record Book(string Title);
    private sealed record Account(string id, string userName);
    private sealed record Entry(string Action);

    private const string Today = "biblioteca-2026-12-07.db";
    private string Folder => Path.Combine(factory.DataDir, "copias");

    private static Task<HttpResponseMessage> Restore(HttpClient c, string fileName = Today) =>
        c.PostAsJsonAsync("/api/backup/restore", new { fileName });

    private static Task<HttpResponseMessage> Add(HttpClient c, string title) =>
        c.PostAsJsonAsync("/api/books", new { title, author = "Autor", genre = "Romance", copies = 1 });

    private static async Task<int> Count(HttpClient c) => (await c.GetFromJsonAsync<Book[]>("/api/books"))!.Length;

    private static object Run(string file, string sql)
    {
        using var db = new SqliteConnection($"Data Source={file};Pooling=False");
        db.Open();
        var command = db.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar() ?? 0L;
    }

    [Fact]
    public async Task Restoring_a_copy_without_accounts_keeps_the_current_ones()
    {
        // A cópia de hoje foi feita ao abrir, antes de existir qualquer conta.
        var c = await factory.CreateLoggedClientAsync();
        await Add(c, "Some");

        (await Restore(c)).EnsureSuccessStatusCode();

        Assert.False((await c.GetFromJsonAsync<Status>("/api/auth/status"))!.setupNeeded);
        Assert.Equal(0, await Count(await factory.LoginAsync()));
        Assert.Contains((await c.GetFromJsonAsync<Entry[]>("/api/audit"))!, e => e.Action == "restore");
    }

    [Fact]
    public async Task Restoring_does_not_bring_back_a_removed_account()
    {
        var c = await factory.CreateLoggedClientAsync();
        var ana = new { userName = "ana", password = "segredo2" };
        (await factory.CreateClient().PostAsJsonAsync("/api/auth/register", ana)).EnsureSuccessStatusCode();
        (await c.PostAsync("/api/backup", null)).EnsureSuccessStatusCode();
        var id = (await c.GetFromJsonAsync<Account[]>("/api/users"))!.Single(a => a.userName == "ana").id;
        (await c.DeleteAsync($"/api/users/{id}")).EnsureSuccessStatusCode();

        (await Restore(c)).EnsureSuccessStatusCode();

        Assert.Single((await c.GetFromJsonAsync<Account[]>("/api/users"))!);
    }

    [Theory]
    [InlineData("DELETE FROM __EFMigrationsHistory")]
    [InlineData("DROP TABLE Loans")]
    public async Task Restore_refuses_a_broken_copy_and_keeps_working(string damage)
    {
        var c = await factory.CreateLoggedClientAsync();
        await Add(c, "Fica");
        (await c.PostAsync("/api/backup", null)).EnsureSuccessStatusCode();
        Run(Path.Combine(Folder, Today), damage);

        var res = await Restore(c);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(1, await Count(c));
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/loans")).StatusCode);
    }

    [Fact]
    public async Task The_copy_made_before_restoring_is_listed()
    {
        var c = await factory.CreateLoggedClientAsync();
        (await Restore(c)).EnsureSuccessStatusCode();

        var files = (await c.GetFromJsonAsync<Backup>("/api/backup"))!.Files;

        var before = Assert.Single(files, f => f.StartsWith("antes-de-restaurar-"));
        (await Restore(c, before)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Wrong_computer_date_does_not_delete_the_new_copy()
    {
        var c = await factory.CreateLoggedClientAsync();
        for (var day = 1; day <= 30; day++)
            File.WriteAllText(Path.Combine(Folder, $"biblioteca-2030-01-{day:00}.db"), "x");

        (await c.PostAsync("/api/backup", null)).EnsureSuccessStatusCode();

        Assert.True(File.Exists(Path.Combine(Folder, Today)));
        Assert.Contains("data do computador", (await c.GetFromJsonAsync<Backup>("/api/backup"))!.Warning);
    }

    [Fact]
    public async Task Todays_copy_is_refreshed_during_the_day()
    {
        var c = await factory.CreateLoggedClientAsync();
        await Add(c, "Novo");

        object books = 0L;
        for (var i = 0; i < 50 && (long)books == 0; i++)
        {
            factory.Clock.Advance(TimeSpan.FromHours(1));
            await Task.Delay(100);
            books = Run(Path.Combine(Folder, Today), "SELECT COUNT(*) FROM Books");
        }

        Assert.Equal(1L, books);
    }

    [Fact]
    public async Task A_leftover_migration_lock_does_not_stop_the_system_from_opening()
    {
        await factory.CreateLoggedClientAsync();
        using var second = new ApiFactory();
        Directory.CreateDirectory(second.DataDir);
        File.Copy(factory.DatabaseFile, second.DatabaseFile);
        Run(second.DatabaseFile, "INSERT OR REPLACE INTO __EFMigrationsLock(Id, Timestamp) VALUES(1, 'x')");

        var opening = Task.Run(() => second.CreateClient());

        Assert.Same(opening, await Task.WhenAny(opening, Task.Delay(TimeSpan.FromSeconds(20))));
    }

    [Fact]
    public async Task A_broken_settings_file_is_warned()
    {
        Directory.CreateDirectory(factory.DataDir);
        File.WriteAllText(Path.Combine(factory.DataDir, "settings.json"), "");
        var c = await factory.CreateLoggedClientAsync();

        Assert.Contains("Escolha a pasta de novo", (await c.GetFromJsonAsync<Backup>("/api/backup"))!.Warning);
    }

    [Fact]
    public async Task Logout_kills_a_copied_cookie()
    {
        await factory.CreateLoggedClientAsync();
        var raw = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var login = await raw.PostAsJsonAsync("/api/auth/login", new { userName = "maria", password = "segredo1" });
        raw.DefaultRequestHeaders.Add("Cookie", login.Headers.GetValues("Set-Cookie").First().Split(';')[0]);
        (await raw.PostAsync("/api/auth/logout", null)).EnsureSuccessStatusCode();
        factory.Clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(HttpStatusCode.Unauthorized, (await raw.GetAsync("/api/books")).StatusCode);
    }

    [Fact]
    public async Task An_hour_without_use_ends_the_session()
    {
        var c = await factory.CreateLoggedClientAsync();
        factory.Clock.Advance(TimeSpan.FromMinutes(61));

        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/books")).StatusCode);
    }

    [Theory]
    [InlineData("maria\u200B")]
    [InlineData("m\u0430ria")]
    public async Task Names_that_look_like_another_are_refused(string userName)
    {
        await factory.CreateLoggedClientAsync();

        var res = await factory.CreateClient()
            .PostAsJsonAsync("/api/auth/register", new { userName, password = "segredo2" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task A_strange_search_text_is_not_an_error()
    {
        var c = await factory.CreateLoggedClientAsync();

        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/books?q=%EF%BF%BE")).StatusCode);
    }

    [Fact]
    public async Task The_same_book_sent_five_times_at_once_enters_once()
    {
        var c = await factory.CreateLoggedClientAsync();

        for (var round = 0; round < 3; round++)
            await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Add(c, $"Igual {round}")));

        Assert.Equal(3, await Count(c));
    }

    public void Dispose() => factory.Dispose();
}
