using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.Users;

/// <summary>
/// Rejects an email that another account already uses (case-insensitive), for every way an account is created or changed.
/// An account without email is allowed. Identity's own <c>RequireUniqueEmail</c> would also require an email, which
/// LDAP and OIDC accounts without directory or provider email do not have. The unique index on the normalized email
/// catches concurrent saves.
/// </summary>
public sealed class UniqueEmailValidator(IdentityErrorDescriber describer) : IUserValidator<ApplicationUser>
{
    public async Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        var email = await manager.GetEmailAsync(user);
        if (string.IsNullOrWhiteSpace(email))
        {
            return IdentityResult.Success;
        }

        return await IsEmailTakenAsync(manager, email, user.Id)
            ? IdentityResult.Failed(describer.DuplicateEmail(email))
            : IdentityResult.Success;
    }

    /// <summary>Whether an account other than <paramref name="exceptId"/> uses <paramref name="email"/> as email.</summary>
    public static Task<bool> IsEmailTakenAsync(UserManager<ApplicationUser> manager, string email, string? exceptId)
    {
        var normalized = manager.NormalizeEmail(email);
        return manager.Users.AnyAsync(u => u.NormalizedEmail == normalized && u.Id != exceptId);
    }
}
