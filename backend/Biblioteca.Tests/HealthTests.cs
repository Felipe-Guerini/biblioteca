using System.Net;

namespace Biblioteca.Tests;

public sealed class HealthTests : IDisposable
{
    private readonly ApiFactory factory = new();

    [Fact]
    public async Task Health_returns_ok_and_creates_database()
    {
        var res = await factory.CreateClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.True(File.Exists(factory.DatabaseFile));
    }

    [Fact]
    public async Task Unknown_api_route_returns_404_and_not_the_screen()
    {
        var client = await factory.CreateLoggedClientAsync();

        var api = await client.GetAsync("/api/nao-existe");
        var screen = await client.GetAsync("/acervo");

        Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
        Assert.Equal(HttpStatusCode.OK, screen.StatusCode);
        Assert.Contains("<title>tela</title>", await screen.Content.ReadAsStringAsync());
    }

    public void Dispose() => factory.Dispose();
}
