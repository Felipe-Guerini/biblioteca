using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Biblioteca.Tests;

/// <summary>Sobe o sistema em memória, com uma pasta de dados descartável e relógio controlado.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _root = Directory.CreateTempSubdirectory("biblioteca-test-").FullName;

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));
    public string DataDir => Path.Combine(_root, "data");
    public string DatabaseFile => Path.Combine(DataDir, "biblioteca.db");

    /// <summary>Cliente já com o administrador "maria" criado e conectado.</summary>
    public async Task<HttpClient> CreateLoggedClientAsync()
    {
        var client = CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/setup", new { userName = "maria", password = "segredo1" });
        res.EnsureSuccessStatusCode();
        return client;
    }

    /// <summary>Entra de novo: depois de adiantar o relógio, a sessão anterior venceu.</summary>
    public async Task<HttpClient> LoginAsync()
    {
        var client = CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { userName = "maria", password = "segredo1" });
        res.EnsureSuccessStatusCode();
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var webRoot = Directory.CreateDirectory(Path.Combine(_root, "wwwroot")).FullName;
        File.WriteAllText(Path.Combine(webRoot, "index.html"), "<!DOCTYPE html><title>tela</title>");

        builder.UseSetting("DataDir", DataDir);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            // UseWebRoot não vale aqui: troca direto de onde os arquivos das telas são lidos,
            // para o teste não depender do React ter sido compilado.
            services.Configure<StaticFileOptions>(o => o.FileProvider = new PhysicalFileProvider(webRoot));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
