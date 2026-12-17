using System.Security.Claims;
using Biblioteca.Api.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Features.Auth;

public record Credentials(string? UserName, string? Password);
public record PasswordChange(string? Current, string? Next);

/// <summary>Rotas de entrada: primeiro uso, login, saída e troca de senha.</summary>
public static class AuthEndpoints
{
    public const int MinPasswordLength = 6;
    private const int MaxLength = 100;
    private const string ShortPassword = "A senha precisa ter pelo menos 6 caracteres.";

    // Impede que dois pedidos ao mesmo tempo criem dois administradores.
    private static readonly SemaphoreSlim SetupLock = new(1, 1);

    public static void MapAuth(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapGet("/status", Status).AllowAnonymous();
        auth.MapPost("/setup", Setup).AllowAnonymous();
        auth.MapPost("/login", Login).AllowAnonymous();
        auth.MapPost("/logout", Logout);
        auth.MapPost("/password", ChangePassword);
    }

    private static async Task<IResult> Status(ClaimsPrincipal user, UserManager<IdentityUser> users) =>
        Results.Ok(new
        {
            setupNeeded = !await users.Users.AnyAsync(),
            userName = user.Identity?.IsAuthenticated == true ? user.Identity.Name : null
        });

    private static async Task<IResult> Setup(
        Credentials body, UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn)
    {
        var name = body.UserName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxLength)
            return ApiError.BadRequest("Informe o nome de usuário.");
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

    private static async Task<IResult> Login(Credentials body, SignInManager<IdentityUser> signIn)
    {
        var ok = !string.IsNullOrWhiteSpace(body.UserName) && !string.IsNullOrEmpty(body.Password) &&
                 (await signIn.PasswordSignInAsync(body.UserName.Trim(), body.Password,
                     isPersistent: false, lockoutOnFailure: false)).Succeeded;

        return ok
            ? Results.Ok()
            : Results.Json(new { error = "Usuário ou senha incorretos." },
                statusCode: StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> Logout(SignInManager<IdentityUser> signIn)
    {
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

        var result = await users.ChangePasswordAsync(user, body.Current ?? "", body.Next);
        if (!result.Succeeded) return ApiError.BadRequest("A senha atual está errada.");

        await signIn.RefreshSignInAsync(user);
        return Results.Ok();
    }
}
