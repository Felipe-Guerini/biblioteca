using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Biblioteca.Api.Features.Auth;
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
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.AddAuthorization();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.ExpireTimeSpan = TimeSpan.FromHours(12);
    options.SlidingExpiration = true;
});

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

// Tudo em /api exige login, menos o que estiver marcado com AllowAnonymous.
// DisableCookieRedirect: sem login a resposta é 401, e não um redirecionamento.
var api = app.MapGroup("/api").RequireAuthorization().DisableCookieRedirect();
api.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
api.MapAuth();
api.MapBooks();
api.MapReaders();
api.MapLoans();
api.MapSummary();
api.Map("/{**rest}", () => ApiError.NotFound("Endereço não encontrado."));
app.MapFallbackToFile("index.html");

app.Run();
