using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Serviços: o que o sistema precisa para funcionar.
builder.Services.AddSingleton(sp =>
    new AppPaths(sp.GetRequiredService<IConfiguration>()["DataDir"] ?? AppPaths.DefaultDataDir));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseSqlite($"Data Source={sp.GetRequiredService<AppPaths>().DatabaseFile}"));

var app = builder.Build();

// Ao iniciar: cria a pasta e o banco, ou atualiza a estrutura dele.
using (var scope = app.Services.CreateScope())
{
    Directory.CreateDirectory(scope.ServiceProvider.GetRequiredService<AppPaths>().DataDir);
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// Telas (React já compilado) e rotas da API.
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.Map("/api/{**rest}", () => ApiError.NotFound("Endereço não encontrado."));
app.MapFallbackToFile("index.html");

app.Run();
