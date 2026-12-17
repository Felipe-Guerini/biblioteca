using System.Security.Claims;
using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Biblioteca.Api.Features.Audit;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Features.Auth;

/// <summary>
/// Há um só administrador: a primeira conta. As outras levam a marca "conta",
/// que diz se ainda esperam aprovação. Quem não tem a marca é o administrador.
/// </summary>
public static class Accounts
{
    public const string Claim = "conta";
    public const string Pending = "pendente";
    public const string Approved = "aprovada";
    public const int MaxPending = 10;
    public const string AdminOnly = "admin";

    public static bool IsAdmin(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && !user.HasClaim(c => c.Type == Claim);

    public static void MapAccounts(this RouteGroupBuilder api)
    {
        var users = api.MapGroup("/users").RequireAuthorization(AdminOnly);
        users.MapGet("", List);
        users.MapPost("/{id}/approve", Approve);
        users.MapDelete("/{id}", Remove);
    }

    private static async Task<IResult> List(AppDbContext db)
    {
        var marks = await db.UserClaims.AsNoTracking()
            .Where(c => c.ClaimType == Claim)
            .ToDictionaryAsync(c => c.UserId, c => c.ClaimValue);
        var users = await db.Users.AsNoTracking().OrderBy(u => u.NormalizedUserName).ToListAsync();
        return Results.Ok(users.Select(u => new
        {
            u.Id,
            u.UserName,
            pending = marks.GetValueOrDefault(u.Id) == Pending,
            isAdmin = !marks.ContainsKey(u.Id)
        }));
    }

    private static async Task<IResult> Approve(string id, UserManager<IdentityUser> users, IAuditService audit)
    {
        if (await users.FindByIdAsync(id) is not { } user) return NotFound();
        var mark = (await users.GetClaimsAsync(user)).FirstOrDefault(c => c.Type == Claim);
        if (mark?.Value == Pending)
        {
            await users.ReplaceClaimAsync(user, mark, new System.Security.Claims.Claim(Claim, Approved));
            await audit.Record("approve-user", user.UserName!);
        }
        return Results.Ok();
    }

    private static async Task<IResult> Remove(string id, UserManager<IdentityUser> users, IAuditService audit)
    {
        if (await users.FindByIdAsync(id) is not { } user) return NotFound();
        if ((await users.GetClaimsAsync(user)).All(c => c.Type != Claim))
            return ApiError.Conflict("O administrador não pode ser removido.");
        await users.DeleteAsync(user);
        await audit.Record("remove-user", user.UserName!);
        return Results.Ok();
    }

    private static IResult NotFound() => ApiError.NotFound("Essa conta não existe mais.");
}
