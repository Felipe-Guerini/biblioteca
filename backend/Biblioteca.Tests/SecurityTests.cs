using System.Net;
using System.Net.Http.Json;
using System.Text;
using Biblioteca.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Biblioteca.Tests;

public sealed class SecurityTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record Error(string error);
    private sealed record Book(int Id, string Title);

    private static async Task<string> ErrorOf(HttpResponseMessage res) =>
        (await res.Content.ReadFromJsonAsync<Error>())!.error;

    private static object NewBook(string title) => new { title, author = "Autor", genre = "Romance", copies = 1 };

    private static Task<HttpResponseMessage> Login(HttpClient c, string password) =>
        c.PostAsJsonAsync("/api/auth/login", new { userName = "maria", password });

    [Fact]
    public async Task Five_wrong_passwords_lock_login_for_5_minutes()
    {
        await factory.CreateLoggedClientAsync();
        var c = factory.CreateClient();
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(c, "errada1")).StatusCode);

        var locked = await Login(c, "segredo1");

        Assert.Equal((HttpStatusCode)429, locked.StatusCode);
        Assert.Equal("Muitas tentativas. Espere 5 minutos e tente de novo.", await ErrorOf(locked));
        factory.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.OK, (await Login(c, "segredo1")).StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/api/health")]
    [InlineData("/api/books")]
    public async Task Responses_carry_security_headers(string url)
    {
        var res = await factory.CreateClient().GetAsync(url);

        string Header(string name) => string.Join(",", res.Headers.GetValues(name));
        Assert.Contains("default-src 'self'", Header("Content-Security-Policy"));
        Assert.Contains("frame-ancestors 'none'", Header("Content-Security-Policy"));
        Assert.Equal("nosniff", Header("X-Content-Type-Options"));
        Assert.Equal("no-referrer", Header("Referrer-Policy"));
        Assert.Equal("DENY", Header("X-Frame-Options"));
        Assert.DoesNotContain("unsafe-", Header("Content-Security-Policy"));
        Assert.Equal("same-origin", Header("Cross-Origin-Opener-Policy"));
        Assert.Equal("same-origin", Header("Cross-Origin-Resource-Policy"));
        Assert.Equal("camera=(), microphone=(), geolocation=()", Header("Permissions-Policy"));
    }

    [Theory]
    [InlineData("http://evil.example")]
    [InlineData("null")]
    [InlineData("http://localhost:5280.evil.example")]
    public async Task Write_with_foreign_origin_is_refused(string origin)
    {
        var c = await factory.CreateLoggedClientAsync();
        c.DefaultRequestHeaders.Add("Origin", origin);

        var res = await c.PostAsJsonAsync("/api/books", NewBook("Invasor"));

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("Pedido recusado.", await ErrorOf(res));
        Assert.Empty((await c.GetFromJsonAsync<Book[]>("/api/books"))!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("http://localhost:5280")]
    public async Task Write_with_allowed_or_missing_origin_passes(string? origin)
    {
        var c = await factory.CreateLoggedClientAsync();
        if (origin is not null) c.DefaultRequestHeaders.Add("Origin", origin);

        Assert.Equal(HttpStatusCode.OK, (await c.PostAsJsonAsync("/api/books", NewBook("Livro"))).StatusCode);
    }

    [Fact]
    public async Task Request_for_another_host_name_is_refused()
    {
        var c = factory.CreateClient();
        c.DefaultRequestHeaders.Host = "evil.example";

        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/health")).StatusCode);
    }

    [Fact]
    public async Task Oversized_fields_are_rejected()
    {
        var c = await factory.CreateLoggedClientAsync();

        var res = await c.PostAsJsonAsync("/api/books", NewBook(new string('a', 10_000)));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Empty((await c.GetFromJsonAsync<Book[]>("/api/books"))!);
    }

    [Fact]
    public async Task Hostile_text_is_stored_and_returned_as_plain_text()
    {
        var c = await factory.CreateLoggedClientAsync();
        const string title = "<script>alert(1)</script>";

        (await c.PostAsJsonAsync("/api/books", NewBook(title))).EnsureSuccessStatusCode();

        Assert.Equal(title, Assert.Single((await c.GetFromJsonAsync<Book[]>("/api/books"))!).Title);
    }

    [Theory]
    [InlineData("'; DROP TABLE Books;--")]
    [InlineData("' OR '1'='1")]
    [InlineData("%")]
    public async Task Search_with_sql_characters_returns_empty_ok(string q)
    {
        var c = await factory.CreateLoggedClientAsync();
        (await c.PostAsJsonAsync("/api/books", NewBook("Vidas Secas"))).EnsureSuccessStatusCode();

        var found = await c.GetFromJsonAsync<Book[]>($"/api/books?q={Uri.EscapeDataString(q)}");

        Assert.Empty(found!);
        Assert.Single((await c.GetFromJsonAsync<Book[]>("/api/books"))!);
    }

    [Theory]
    [InlineData("{ isso não é json", "application/json")]
    [InlineData("{\"copies\":\"muitos\"}", "application/json")]
    [InlineData("title=x", "application/x-www-form-urlencoded")]
    public async Task Malformed_json_returns_400_in_portuguese(string body, string type)
    {
        var c = await factory.CreateLoggedClientAsync();

        var res = await c.PostAsync("/api/books", new StringContent(body, Encoding.UTF8, type));

        Assert.InRange((int)res.StatusCode, 400, 415);
        Assert.Equal("Não deu para entender o pedido. Atualize a tela e tente de novo.", await ErrorOf(res));
    }

    [Fact]
    public async Task Unhandled_error_returns_500_without_details()
    {
        var c = await factory.CreateLoggedClientAsync();
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync("DROP TABLE Loans");

        var res = await c.GetAsync("/api/loans");

        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", body);
        Assert.DoesNotContain("SQLite", body);
        Assert.Equal("Algo deu errado. Tente de novo.", await ErrorOf(res));
        Assert.Contains("Loans", File.ReadAllText(Path.Combine(factory.DataDir, "erros.log")));
    }

    [Fact]
    public async Task Password_change_ends_other_sessions()
    {
        var first = await factory.CreateLoggedClientAsync();
        var second = await factory.LoginAsync();
        // A sessão é conferida a partir do instante seguinte ao da entrada.
        factory.Clock.Advance(TimeSpan.FromSeconds(2));

        (await first.PostAsJsonAsync("/api/auth/password", new { current = "segredo1", next = "outrasenha" }))
            .EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/books")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/api/books")).StatusCode);
    }

    [Fact]
    public async Task Simultaneous_guesses_cannot_get_past_the_lock()
    {
        await factory.CreateLoggedClientAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => Login(factory.CreateClient(), "errada1")));

        Assert.Equal(5, results.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));
        Assert.Equal(25, results.Count(r => r.StatusCode == (HttpStatusCode)429));
    }

    [Fact]
    public async Task Wrong_current_password_also_counts_toward_the_lock()
    {
        var c = await factory.CreateLoggedClientAsync();
        Task<HttpResponseMessage> Change(string current) =>
            c.PostAsJsonAsync("/api/auth/password", new { current, next = "outrasenha" });
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.BadRequest, (await Change("errada1")).StatusCode);

        Assert.Equal((HttpStatusCode)429, (await Change("segredo1")).StatusCode);
    }

    public void Dispose() => factory.Dispose();
}
