using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Users;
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
public sealed class OidcUserSync(SlotterUserManager userManager, ApplicationDbContext db, IOptions<OidcOptions> options, ILogger<OidcUserSync> logger)
{
    /// <param name="subject">Provider key of the external login (<c>ExternalLoginInfo.ProviderKey</c>, the <c>sub</c> claim).</param>
    /// <param name="principal">Claims of the external sign-in.</param>
    /// <param name="confirmation">Applied to a new account: when it accepted the terms and confirmed the privacy policy.</param>
    public async Task<OidcSyncResult> CreateOrUpdateAsync(string subject, ClaimsPrincipal principal, LegalConfirmationTimes? confirmation = null)
    {
        var profile = OidcClaimMapper.Map(principal, options.Value.ClaimMapping);
        var user = await userManager.FindByLoginAsync(OidcOptions.Scheme, subject);
        if (user is null)
        {
            return await CreateAsync(subject, profile, confirmation);
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            // The sign-in will be refused; keep the profile as it is.
            return OidcSyncResult.Linked(user);
        }

        await UpdateAsync(user, profile);
        return OidcSyncResult.Linked(user);
    }

    /// <summary>
    /// For a subject without account: why an account could not be created (as <see cref="OidcSyncResult.Rejected"/>), or null if it
    /// can. Lets the sign-in reject before asking for the legal confirmation.
    /// </summary>
    public async Task<OidcSyncResult?> CheckNewAsync(string subject, ClaimsPrincipal principal) =>
        await CheckAsync(subject, OidcClaimMapper.Map(principal, options.Value.ClaimMapping));

    private async Task<OidcSyncResult?> CheckAsync(string subject, OidcProfile profile)
    {
        if (profile.UserName is null)
        {
            logger.LogWarning("OIDC sign-in of subject {Subject} without user name and verified email claim.", subject);
            return OidcSyncResult.Rejected(SignInFailureReasons.MissingClaims, null);
        }

        if (await IsUserNameTakenAsync(profile.UserName, null) || (profile.Email is not null && await UniqueEmailValidator.IsEmailTakenAsync(userManager, profile.Email, null)))
        {
            logger.LogWarning("OIDC user {UserName} matches an existing account that is not linked to the provider.", profile.UserName);
            return OidcSyncResult.Rejected(SignInFailureReasons.AccountConflict, profile.UserName);
        }

        return null;
    }

    private async Task<OidcSyncResult> CreateAsync(string subject, OidcProfile profile, LegalConfirmationTimes? confirmation)
    {
        if (await CheckAsync(subject, profile) is { } rejected)
        {
            return rejected;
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
        confirmation?.ApplyTo(user);

        var created = await userManager.CreateWithLoginAsync(user, new UserLoginInfo(OidcOptions.Scheme, subject, options.Value.DisplayName));
        if (!created.Succeeded)
        {
            logger.LogError("Could not create OIDC user {UserName}: {Errors}", profile.UserName, Describe(created));
            var duplicate = created.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateUserName) or nameof(IdentityErrorDescriber.DuplicateEmail));
            return OidcSyncResult.Rejected(duplicate ? SignInFailureReasons.AccountConflict : SignInFailureReasons.NotAllowed, profile.UserName);
        }

        await ApplyAttributesAsync(user, profile);
        logger.LogInformation("Created local account for OIDC user {UserName}.", profile.UserName);
        return OidcSyncResult.Linked(user);
    }

    private async Task UpdateAsync(ApplicationUser user, OidcProfile profile)
    {
        user.FirstName = profile.FirstName ?? user.FirstName;
        user.LastName = profile.LastName ?? user.LastName;

        if (profile.Email is not null && !string.Equals(profile.Email, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            if (await UniqueEmailValidator.IsEmailTakenAsync(userManager, profile.Email, user.Id))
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

        await ApplyAttributesAsync(user, profile);
    }

    /// <summary>Mapped attributes are overwritten on every sign-in; a missing or empty claim removes the stored value.</summary>
    private async Task ApplyAttributesAsync(ApplicationUser user, OidcProfile profile)
    {
        if ((await UserAttributeStore.ApplyAsync(db, user.Id, profile.Attributes)).Count > 0)
        {
            await db.SaveChangesAsync();
        }
    }

    private Task<bool> IsUserNameTakenAsync(string userName, string? exceptId)
    {
        var normalized = userManager.NormalizeName(userName);
        return userManager.Users.AnyAsync(u => u.NormalizedUserName == normalized && u.Id != exceptId);
    }


    private static string Describe(IdentityResult result) => string.Join(", ", result.Errors.Select(e => e.Code));
}

/// <summary>Attributes mapped in <c>Oidc:ClaimMapping:Attributes</c> come from the provider for OIDC accounts.</summary>
public sealed class OidcAttributeSource(IOptionsMonitor<OidcOptions> options) : IUserAttributeSource
{
    public LoginMethod Method => LoginMethod.Oidc;

    public IReadOnlySet<string> Keys => options.CurrentValue.ClaimMapping.Attributes.Keys.ToHashSet(StringComparer.Ordinal);
}
