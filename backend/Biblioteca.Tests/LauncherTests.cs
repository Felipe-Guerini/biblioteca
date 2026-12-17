using System.Net.Http.Json;
using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Biblioteca.Api.Features.Loans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Biblioteca.Tests;

public sealed class LauncherTests : IDisposable
{
    private readonly ApiFactory factory = new();

    private sealed record Status(bool SetupNeeded, string? UserName);

    private async Task<T> WithDatabase<T>(Func<AppDbContext, LoanService, Task<T>> work)
    {
        using var scope = factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<LoanService>());
    }

    private Task<bool> Seed() => WithDatabase(async (db, loans) => { await DemoSeed.Run(db, loans.Today); return true; });

    private Task<(int, int)> Counts() =>
        WithDatabase(async (db, _) => (await db.Books.CountAsync(), await db.Loans.CountAsync()));

    [Theory]
    [InlineData(LaunchMode.Normal)]
    [InlineData(LaunchMode.ResetPassword, "--redefinir-senha")]
    [InlineData(LaunchMode.Demo, "--demo")]
    [InlineData(LaunchMode.Normal, "--urls", "http://localhost:5280")]
    public void Parse_recognizes_reset_and_demo(LaunchMode expected, params string[] args) =>
        Assert.Equal(expected, Launcher.Parse(args));

    [Fact]
    public async Task Reset_password_keeps_books_and_loans()
    {
        var c = await factory.CreateLoggedClientAsync();
        await Seed();
        var before = await Counts();

        await WithDatabase(async (db, _) => { await Launcher.ResetPassword(db); return true; });

        var status = await factory.CreateClient().GetFromJsonAsync<Status>("/api/auth/status");
        Assert.True(status!.SetupNeeded);
        Assert.Equal(before, await Counts());
        Assert.True(before.Item2 > 0);
        // Quem estava conectado perde o acesso.
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized,
            await Later(c));
    }

    private async Task<System.Net.HttpStatusCode> Later(HttpClient c)
    {
        factory.Clock.Advance(TimeSpan.FromSeconds(2));
        return (await c.GetAsync("/api/books")).StatusCode;
    }

    [Fact]
    public async Task Demo_seed_does_nothing_on_a_database_with_books()
    {
        var c = await factory.CreateLoggedClientAsync();
        (await c.PostAsJsonAsync("/api/books", new { title = "Meu", author = "Eu", genre = "Romance", copies = 1 }))
            .EnsureSuccessStatusCode();

        await Seed();

        Assert.Equal((1, 0), await Counts());
    }

    [Fact]
    public void Second_instance_is_detected_however_the_folder_is_written()
    {
        var folder = factory.DataDir;
        using var first = Launcher.TryBecomeOnlyInstance(folder);

        Assert.NotNull(first);
        Assert.Null(Launcher.TryBecomeOnlyInstance(folder.Replace('\\', '/').ToUpperInvariant() + "/"));
    }

    public void Dispose() => factory.Dispose();
}
