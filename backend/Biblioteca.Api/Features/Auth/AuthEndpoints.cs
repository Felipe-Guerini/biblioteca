using System.Security.Claims;
using System.Text.RegularExpressions;
using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Features.Auth;

public record Credentials(string? UserName, string? Password);
public record PasswordChange(string? Current, string? Next);

/// <summary>Rotas de entrada: primeiro uso, cadastro, login, saída e troca de senha.</summary>
public static class AuthEndpoints
{
    public const int MinPasswordLength = 6;
    private const int MaxLength = 100;
    private const string ShortPassword = "A senha precisa ter pelo menos 6 caracteres.";
    private const string BadName = "No nome, use só letras, números, espaço, ponto ou hífen.";

    // Sem letras invisíveis ou de outro alfabeto: um nome não pode se passar por outro.
    private static bool LooksClear(string name) =>
        Regex.IsMatch(name, "^[A-Za-zÀ-ÖØ-öø-ÿ0-9 ._-]+$");

    // Impede que dois pedidos ao mesmo tempo criem dois administradores.
    private static readonly SemaphoreSlim SetupLock = new(1, 1);

    // Uma senha por vez: sem isso, muitas tentativas juntas passariam antes de o bloqueio contar.
    private static readonly SemaphoreSlim PasswordLock = new(1, 1);
    private const string TooMany = "Muitas tentativas. Espere 5 minutos e tente de novo.";

    private static async Task<IResult> OneAtATime(Func<Task<IResult>> check)
    {
        await PasswordLock.WaitAsync();
        try { return await check(); }
        finally { PasswordLock.Release(); }
    }

    private static IResult Locked() =>
        Results.Json(new { error = TooMany }, statusCode: StatusCodes.Status429TooManyRequests);

    public static void MapAuth(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapGet("/status", Status).AllowAnonymous();
        auth.MapPost("/setup", Setup).AllowAnonymous();
        auth.MapPost("/register", Register).AllowAnonymous();
        auth.MapPost("/login", (Credentials body, UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn) =>
            OneAtATime(() => Login(body, users, signIn))).AllowAnonymous();
        auth.MapPost("/logout", Logout);
        auth.MapPost("/password", (PasswordChange body, ClaimsPrincipal principal,
            UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn) =>
            OneAtATime(() => ChangePassword(body, principal, users, signIn)));
    }

    private static async Task<IResult> Status(ClaimsPrincipal user, UserManager<IdentityUser> users) =>
        Results.Ok(new
        {
            setupNeeded = !await users.Users.AnyAsync(),
            userName = user.Identity?.IsAuthenticated == true ? user.Identity.Name : null,
            isAdmin = Accounts.IsAdmin(user)
        });

    private static async Task<IResult> Setup(
        Credentials body, UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn)
    {
        var name = body.UserName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxLength)
            return ApiError.BadRequest("Informe o nome de usuário.");
        name = name.Normalize();
        if (!LooksClear(name)) return ApiError.BadRequest(BadName);
        if (body.Password is not { Length: >= MinPasswordLength and <= MaxLength })
            return ApiError.BadRequest(ShortPassword);

        await SetupLock.WaitAsync();
        try
        {
            if (await users.Users.AnyAsync())
                return ApiError.Conflict("O administrador já foi criado. Entre com o seu usuário e senha.");

            var admin = new IdentityUser(name);
            var result = await users.CreateAsync(admin, body.Password);
            if (!result.Succeeded)
                return ApiError.BadRequest("Não foi possível criar o usuário. Tente outro nome.");

            await signIn.SignInAsync(admin, isPersistent: false);
            return Results.Ok();
        }
        finally
        {
            SetupLock.Release();
        }
    }

    private static async Task<IResult> Register(Credentials body, UserManager<IdentityUser> users, AppDbContext db)
    {
        var name = body.UserName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxLength)
            return ApiError.BadRequest("Informe o nome de usuário.");
        name = name.Normalize();
        if (!LooksClear(name)) return ApiError.BadRequest(BadName);
        if (body.Password is not { Length: >= MinPasswordLength and <= MaxLength })
            return ApiError.BadRequest(ShortPassword);

        await SetupLock.WaitAsync();
        try
        {
            if (!await users.Users.AnyAsync())
                return ApiError.Conflict("Crie primeiro o administrador.");
            if (await db.UserClaims.CountAsync(c => c.ClaimValue == Accounts.Pending) >= Accounts.MaxPending)
                return Results.Json(new { error = "Há cadastros demais esperando. Fale com o administrador." },
                    statusCode: StatusCodes.Status429TooManyRequests);
            if (await users.FindByNameAsync(name) is not null)
                return ApiError.Conflict("Esse nome já existe. Escolha outro.");

            // Junto ou nada: uma conta sem a marca valeria como administrador.
            await using var transaction = await db.Database.BeginTransactionAsync();
            var user = new IdentityUser(name);
            if (!(await users.CreateAsync(user, body.Password)).Succeeded ||
                !(await users.AddClaimAsync(user, new Claim(Accounts.Claim, Accounts.Pending))).Succeeded)
                return ApiError.BadRequest("Não foi possível criar o usuário. Tente outro nome.");
            await transaction.CommitAsync();
            return Results.Ok();
        }
        finally
        {
            SetupLock.Release();
        }
    }

    private static async Task<IResult> Login(
        Credentials body, UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn)
    {
        var user = string.IsNullOrWhiteSpace(body.UserName) ? null : await users.FindByNameAsync(body.UserName.Trim());
        if (user is not null && await users.IsLockedOutAsync(user)) return Locked();

        var ok = false;
        if (user is not null && body.Password is { Length: > 0 and <= MaxLength })
        {
            // Conta que ainda não foi aprovada: só avisa isso a quem acertou a senha.
            if ((await users.GetClaimsAsync(user)).Any(c => c.Type == Accounts.Claim && c.Value == Accounts.Pending))
            {
                if ((await signIn.CheckPasswordSignInAsync(user, body.Password, lockoutOnFailure: true)).Succeeded)
                    return Results.Json(new { error = "Seu cadastro ainda espera a aprovação do administrador." },
                        statusCode: StatusCodes.Status403Forbidden);
            }
            else
                ok = (await signIn.PasswordSignInAsync(user, body.Password,
                    isPersistent: false, lockoutOnFailure: true)).Succeeded;
        }

        return ok
            ? Results.Ok()
            : Results.Json(new { error = "Usuário ou senha incorretos." },
                statusCode: StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> Logout(
        ClaimsPrincipal principal, UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn)
    {
        // Também vale para uma cópia do cookie guardada por alguém.
        if (await users.GetUserAsync(principal) is { } user) await users.UpdateSecurityStampAsync(user);
        await signIn.SignOutAsync();
        return Results.Ok();
    }

    private static async Task<IResult> ChangePassword(
        PasswordChange body, ClaimsPrincipal principal,
        UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn)
    {
        if (body.Next is not { Length: >= MinPasswordLength and <= MaxLength })
            return ApiError.BadRequest(ShortPassword);

        var user = await users.GetUserAsync(principal);
        if (user is null) return Results.Unauthorized();
        if (await users.IsLockedOutAsync(user)) return Locked();

        var result = await users.ChangePasswordAsync(user, body.Current ?? "", body.Next);
        if (!result.Succeeded)
        {
            await users.AccessFailedAsync(user);
            return ApiError.BadRequest("A senha atual está errada.");
        }

        await signIn.RefreshSignInAsync(user);
        return Results.Ok();
    }
}
