using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Biblioteca.Api.Features.Audit;
using Biblioteca.Api.Features.Auth;
using Biblioteca.Api.Features.Backup;
using Biblioteca.Api.Features.Books;
using Biblioteca.Api.Features.Loans;
using Biblioteca.Api.Features.Readers;
using Biblioteca.Api.Features.Summary;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Serviços: o que o sistema precisa para funcionar.
builder.Services.AddSingleton(sp =>
    new AppPaths(sp.GetRequiredService<IConfiguration>()["DataDir"] ?? AppPaths.DefaultDataDir));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LoanService>();
builder.Services.AddSingleton<BackupService>();
builder.Services.AddHostedService<DailyBackup>();
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseSqlite($"Data Source={sp.GetRequiredService<AppPaths>().DatabaseFile}"));

// Login: senha guardada só como hash e sessão num cookie que o navegador não deixa ler.
builder.Services
    .AddIdentityCore<IdentityUser>(options =>
    {
        options.Password.RequiredLength = AuthEndpoints.MinPasswordLength;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.User.AllowedUserNameCharacters = ""; // aceita acentos e espaços
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddUserManager<ClockedUserManager>()
    .AddSignInManager();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.AddAuthorization();
// Confere a sessão a cada pedido: trocar a senha derruba as outras sessões na hora.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.ExpireTimeSpan = TimeSpan.FromHours(12);
    options.SlidingExpiration = true;
});

// Limites: o sistema é de um PC só, então pedidos grandes ou conexões demais são sinal de problema.
builder.WebHost.ConfigureKestrel(o =>
{
    o.Limits.MaxRequestBodySize = 100 * 1024;
    o.Limits.MaxConcurrentConnections = 100;
    o.AddServerHeader = false;
});
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuditService, AuditService>();

var app = builder.Build();

// Ao iniciar: cria a pasta e o banco, ou atualiza a estrutura dele.
using (var scope = app.Services.CreateScope())
{
    Directory.CreateDirectory(scope.ServiceProvider.GetRequiredService<AppPaths>().DataDir);
    var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;
    var backup = app.Services.GetRequiredService<BackupService>();

    // Antes de mudar a estrutura de um banco que já existe, guarda uma cópia dele.
    if (File.Exists(scope.ServiceProvider.GetRequiredService<AppPaths>().DatabaseFile) && database.GetPendingMigrations().Any())
        backup.CopyBefore("atualizar");

    database.Migrate();
    // Cópia do dia. Se falhar, vira aviso na tela; o sistema abre do mesmo jeito.
    backup.Copy(overwrite: false);
}

// Proteções, valendo para tudo que vem depois.
app.UseSecurityHeaders();
app.UseFriendlyErrors();
app.UseOriginCheck();
// O login vem depois, para as respostas 401 também saírem com as proteções.
app.UseAuthentication();
app.UseAuthorization();

// Telas (React já compilado) e rotas da API.
app.UseDefaultFiles();
app.UseStaticFiles();

// Tudo em /api exige login, menos o que estiver marcado com AllowAnonymous.
// DisableCookieRedirect: sem login a resposta é 401, e não um redirecionamento.
var api = app.MapGroup("/api").RequireAuthorization().DisableCookieRedirect();
api.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
api.MapAuth();
api.MapBooks();
api.MapReaders();
api.MapLoans();
api.MapSummary();
api.MapAudit();
api.MapBackup();
api.Map("/{**rest}", () => ApiError.NotFound("Endereço não encontrado."));
app.MapFallbackToFile("index.html");

app.Run();
