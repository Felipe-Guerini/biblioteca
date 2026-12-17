using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Biblioteca.Api.Features.Auth;

/// <summary>
/// O Identity conta o bloqueio de senha pelo relógio do computador, direto.
/// Aqui passa a usar o relógio do sistema, o mesmo do resto, que os testes conseguem adiantar.
/// </summary>
public sealed class ClockedUserManager(
    TimeProvider clock,
    IUserStore<IdentityUser> store,
    IOptions<IdentityOptions> options,
    IPasswordHasher<IdentityUser> hasher,
    IEnumerable<IUserValidator<IdentityUser>> userValidators,
    IEnumerable<IPasswordValidator<IdentityUser>> passwordValidators,
    ILookupNormalizer normalizer,
    IdentityErrorDescriber errors,
    IServiceProvider services,
    ILogger<UserManager<IdentityUser>> logger)
    : UserManager<IdentityUser>(store, options, hasher, userValidators, passwordValidators, normalizer, errors, services, logger)
{
    public override async Task<bool> IsLockedOutAsync(IdentityUser user) =>
        await GetLockoutEndDateAsync(user) > clock.GetUtcNow();

    public override async Task<IdentityResult> AccessFailedAsync(IdentityUser user)
    {
        var result = await base.AccessFailedAsync(user);
        if (result.Succeeded && await GetLockoutEndDateAsync(user) > DateTimeOffset.UtcNow)
            return await SetLockoutEndDateAsync(user, clock.GetUtcNow() + Options.Lockout.DefaultLockoutTimeSpan);
        return result;
    }
}
