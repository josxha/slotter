using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Authentication;

/// <summary>Outcome of <see cref="OidcUserSync.CreateOrUpdateAsync"/>.</summary>
/// <param name="User">The linked account, or <c>null</c> if the sign-in is rejected.</param>
/// <param name="FailureReason">A <see cref="SignInFailureReasons"/> value if rejected.</param>
/// <param name="UserName">User name from the claims, for the failure event.</param>
public sealed record OidcSyncResult(ApplicationUser? User, string? FailureReason, string? UserName)
{
    public static OidcSyncResult Linked(ApplicationUser user) => new(user, null, user.UserName);

    public static OidcSyncResult Rejected(string reason, string? userName) => new(null, reason, userName);
}

/// <summary>
/// Creates or updates the local account for a user who signed in through OIDC. Accounts are found only by provider and
/// subject; an existing account with the same user name or email is never taken over.
/// </summary>
public sealed class OidcUserSync(UserManager<ApplicationUser> userManager, IOptions<OidcOptions> options, ILogger<OidcUserSync> logger)
{
    public async Task<OidcSyncResult> CreateOrUpdateAsync(ClaimsPrincipal principal)
    {
        var profile = OidcClaimMapper.Map(principal, options.Value.ClaimMapping);
        if (profile is null)
        {
            logger.LogWarning("OIDC sign-in without subject claim.");
            return OidcSyncResult.Rejected(SignInFailureReasons.MissingClaims, null);
        }

        var user = await userManager.FindByLoginAsync(OidcOptions.Scheme, profile.Subject);
        if (user is null)
        {
            return await CreateAsync(profile);
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            // The sign-in will be refused; keep the profile as it is.
            return OidcSyncResult.Linked(user);
        }

        await UpdateAsync(user, profile);
        return OidcSyncResult.Linked(user);
    }

    private async Task<OidcSyncResult> CreateAsync(OidcProfile profile)
    {
        if (profile.UserName is null)
        {
            logger.LogWarning("OIDC sign-in of subject {Subject} without user name and email claim.", profile.Subject);
            return OidcSyncResult.Rejected(SignInFailureReasons.MissingClaims, null);
        }

        if (await IsUserNameTakenAsync(profile.UserName, null) || (profile.Email is not null && await IsEmailTakenAsync(profile.Email, null)))
        {
            logger.LogWarning("OIDC user {UserName} matches an existing account that is not linked to the provider.", profile.UserName);
            return OidcSyncResult.Rejected(SignInFailureReasons.AccountConflict, profile.UserName);
        }

        var user = new ApplicationUser
        {
            UserName = profile.UserName,
            Email = profile.Email,
            EmailConfirmed = true, // the provider is trusted for this address
            FirstName = profile.FirstName,
            LastName = profile.LastName,
            LoginMethod = LoginMethod.Oidc,
        };

        var created = await userManager.CreateAsync(user);
        if (!created.Succeeded)
        {
            logger.LogError("Could not create OIDC user {UserName}: {Errors}", profile.UserName, Describe(created));
            var duplicate = created.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateUserName) or nameof(IdentityErrorDescriber.DuplicateEmail));
            return OidcSyncResult.Rejected(duplicate ? SignInFailureReasons.AccountConflict : SignInFailureReasons.NotAllowed, profile.UserName);
        }

        var linked = await userManager.AddLoginAsync(user, new UserLoginInfo(OidcOptions.Scheme, profile.Subject, options.Value.DisplayName));
        if (!linked.Succeeded)
        {
            logger.LogError("Could not link OIDC user {UserName}: {Errors}", profile.UserName, Describe(linked));
            await userManager.DeleteAsync(user);
            return OidcSyncResult.Rejected(SignInFailureReasons.AccountConflict, profile.UserName);
        }

        logger.LogInformation("Created local account for OIDC user {UserName}.", profile.UserName);
        return OidcSyncResult.Linked(user);
    }

    private async Task UpdateAsync(ApplicationUser user, OidcProfile profile)
    {
        user.FirstName = profile.FirstName ?? user.FirstName;
        user.LastName = profile.LastName ?? user.LastName;

        if (profile.Email is not null && !string.Equals(profile.Email, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            if (await IsEmailTakenAsync(profile.Email, user.Id))
            {
                logger.LogWarning("Email of OIDC user {UserName} not changed: the address belongs to another account.", user.UserName);
            }
            else
            {
                user.Email = profile.Email;
                user.NormalizedEmail = userManager.NormalizeEmail(profile.Email);
            }
        }

        user.EmailConfirmed = true;

        if (profile.UserName is not null && !string.Equals(profile.UserName, user.UserName, StringComparison.OrdinalIgnoreCase))
        {
            if (await IsUserNameTakenAsync(profile.UserName, user.Id))
            {
                logger.LogWarning("User name of OIDC user {UserName} not changed to {NewUserName}: it belongs to another account.",
                    user.UserName, profile.UserName);
            }
            else
            {
                user.UserName = profile.UserName;
                user.NormalizedUserName = userManager.NormalizeName(profile.UserName);
            }
        }

        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            logger.LogError("Could not update OIDC user {UserName}: {Errors}", user.UserName, Describe(result));
        }
    }

    private Task<bool> IsUserNameTakenAsync(string userName, string? exceptId)
    {
        var normalized = userManager.NormalizeName(userName);
        return userManager.Users.AnyAsync(u => u.NormalizedUserName == normalized && u.Id != exceptId);
    }

    private Task<bool> IsEmailTakenAsync(string email, string? exceptId)
    {
        var normalized = userManager.NormalizeEmail(email);
        return userManager.Users.AnyAsync(u => u.NormalizedEmail == normalized && u.Id != exceptId);
    }

    private static string Describe(IdentityResult result) => string.Join(", ", result.Errors.Select(e => e.Code));
}
