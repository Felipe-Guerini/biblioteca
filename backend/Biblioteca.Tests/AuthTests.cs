using System.Net;
using System.Net.Http.Json;

namespace Biblioteca.Tests;

public sealed class AuthTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record Status(bool SetupNeeded, string? UserName);
    private sealed record Error(string error);

    private static Task<Status?> StatusOf(HttpClient c) => c.GetFromJsonAsync<Status>("/api/auth/status");

    private static Task<HttpResponseMessage> Send(HttpClient c, string route, object body) =>
        c.PostAsJsonAsync($"/api/auth/{route}", body);

    [Fact]
    public async Task Fresh_install_needs_setup()
    {
        var status = await StatusOf(factory.CreateClient());

        Assert.True(status!.SetupNeeded);
        Assert.Null(status.UserName);
    }

    [Fact]
    public async Task Setup_logs_in_the_admin()
    {
        var client = await factory.CreateLoggedClientAsync();

        var status = await StatusOf(client);

        Assert.False(status!.SetupNeeded);
        Assert.Equal("maria", status.UserName);
    }

    [Fact]
    public async Task Setup_accepts_name_with_accent_and_space()
    {
        var res = await Send(factory.CreateClient(), "setup", new { userName = "Jo\u00e3o da Silva", password = "segredo1" });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Theory]
    [InlineData("", "segredo1")]
    [InlineData("maria", "123")]
    [InlineData(null, null)]
    public async Task Setup_rejects_missing_name_or_short_password(string? userName, string? password)
    {
        var res = await Send(factory.CreateClient(), "setup", new { userName, password });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Second_setup_is_rejected()
    {
        await factory.CreateLoggedClientAsync();

        var res = await Send(factory.CreateClient(), "setup", new { userName = "outra", password = "segredo1" });

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_returns_401_in_portuguese()
    {
        await factory.CreateLoggedClientAsync();

        var res = await Send(factory.CreateClient(), "login", new { userName = "maria", password = "errada1" });

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal("Usu\u00e1rio ou senha incorretos.", (await res.Content.ReadFromJsonAsync<Error>())!.error);
    }

    [Fact]
    public async Task Protected_route_without_login_returns_401()
    {
        var res = await factory.CreateClient().GetAsync("/api/books");

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var client = await factory.CreateLoggedClientAsync();

        await client.PostAsync("/api/auth/logout", null);

        Assert.Null((await StatusOf(client))!.UserName);
    }

    [Fact]
    public async Task Password_change_replaces_the_old_one()
    {
        var client = await factory.CreateLoggedClientAsync();

        var wrong = await Send(client, "password", new { current = "errada1", next = "novasenha" });
        var ok = await Send(client, "password", new { current = "segredo1", next = "novasenha" });
        var login = await Send(factory.CreateClient(), "login", new { userName = "maria", password = "novasenha" });

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    public void Dispose() => factory.Dispose();
}