using System.Net;
using System.Net.Http.Json;

namespace Biblioteca.Tests;

/// <summary>Cadastro de outras pessoas, com aprovação do único administrador.</summary>
public sealed class AccountTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record Error(string error);
    private sealed record Status(string? userName, bool isAdmin);
    private sealed record Account(string id, string userName, bool pending, bool isAdmin);

    private static object Ana => new { userName = "ana", password = "segredo2" };

    private static async Task<string> ErrorOf(HttpResponseMessage res) =>
        (await res.Content.ReadFromJsonAsync<Error>())!.error;

    private static async Task<Account> Find(HttpClient admin, string name) =>
        (await admin.GetFromJsonAsync<Account[]>("/api/users"))!.Single(a => a.userName == name);

    /// <summary>"ana" se cadastra, o administrador aprova e ela entra.</summary>
    private async Task<(HttpClient Admin, HttpClient Ana)> WithApprovedMember()
    {
        var admin = await factory.CreateLoggedClientAsync();
        var ana = factory.CreateClient();
        (await ana.PostAsJsonAsync("/api/auth/register", Ana)).EnsureSuccessStatusCode();
        var id = (await Find(admin, "ana")).id;
        (await admin.PostAsync($"/api/users/{id}/approve", null)).EnsureSuccessStatusCode();
        (await ana.PostAsJsonAsync("/api/auth/login", Ana)).EnsureSuccessStatusCode();
        return (admin, ana);
    }

    [Fact]
    public async Task New_account_cannot_enter_before_approval()
    {
        await factory.CreateLoggedClientAsync();
        var ana = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await ana.PostAsJsonAsync("/api/auth/register", Ana)).StatusCode);

        var login = await ana.PostAsJsonAsync("/api/auth/login", Ana);

        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("Seu cadastro ainda espera a aprovação do administrador.", await ErrorOf(login));
        Assert.Equal(HttpStatusCode.Unauthorized, (await ana.GetAsync("/api/books")).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_does_not_reveal_that_account_is_pending()
    {
        await factory.CreateLoggedClientAsync();
        var c = factory.CreateClient();
        await c.PostAsJsonAsync("/api/auth/register", Ana);

        var res = await c.PostAsJsonAsync("/api/auth/login", new { userName = "ana", password = "errada1" });

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Approved_member_enters_and_is_not_admin()
    {
        var (admin, ana) = await WithApprovedMember();

        Assert.Equal(HttpStatusCode.OK, (await ana.GetAsync("/api/books")).StatusCode);
        Assert.False((await ana.GetFromJsonAsync<Status>("/api/auth/status"))!.isAdmin);
        Assert.True((await admin.GetFromJsonAsync<Status>("/api/auth/status"))!.isAdmin);
    }

    [Fact]
    public async Task Member_cannot_manage_accounts_or_replace_data()
    {
        var (admin, ana) = await WithApprovedMember();
        var id = (await Find(admin, "maria")).id;

        var forbidden = new[]
        {
            await ana.GetAsync("/api/users"),
            await ana.PostAsync($"/api/users/{id}/approve", null),
            await ana.DeleteAsync($"/api/users/{id}"),
            await ana.PostAsJsonAsync("/api/backup/restore", new { fileName = "x.db" }),
            await ana.PutAsJsonAsync("/api/backup/folder", new { folder = factory.DataDir }),
        };

        Assert.All(forbidden, res => Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode));
    }

    [Fact]
    public async Task Removed_member_loses_the_session_at_once()
    {
        var (admin, ana) = await WithApprovedMember();
        var id = (await Find(admin, "ana")).id;

        (await admin.DeleteAsync($"/api/users/{id}")).EnsureSuccessStatusCode();
        factory.Clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(HttpStatusCode.Unauthorized, (await ana.GetAsync("/api/books")).StatusCode);
    }

    [Fact]
    public async Task Admin_cannot_be_removed()
    {
        var admin = await factory.CreateLoggedClientAsync();

        var res = await admin.DeleteAsync($"/api/users/{(await Find(admin, "maria")).id}");

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Theory]
    [InlineData("MARIA", "segredo2", HttpStatusCode.Conflict)]
    [InlineData("  ", "segredo2", HttpStatusCode.BadRequest)]
    [InlineData("bia", "123", HttpStatusCode.BadRequest)]
    public async Task Register_refuses_bad_data(string userName, string password, HttpStatusCode expected)
    {
        await factory.CreateLoggedClientAsync();

        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", new { userName, password });

        Assert.Equal(expected, res.StatusCode);
    }

    [Fact]
    public async Task Register_is_refused_before_there_is_an_admin()
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", Ana);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Only_10_accounts_can_wait_for_approval()
    {
        await factory.CreateLoggedClientAsync();
        var c = factory.CreateClient();
        for (var i = 0; i < 10; i++)
            (await c.PostAsJsonAsync("/api/auth/register", new { userName = $"p{i}", password = "segredo2" }))
                .EnsureSuccessStatusCode();

        var res = await c.PostAsJsonAsync("/api/auth/register", Ana);

        Assert.Equal((HttpStatusCode)429, res.StatusCode);
    }

    public void Dispose() => factory.Dispose();
}
