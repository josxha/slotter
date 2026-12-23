using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Slotter.Data;
using Slotter.Users;

namespace Slotter.Authentication;

/// <summary>
/// Creates or updates the local account for a user who signed in through LDAP.
/// </summary>
public sealed class LdapUserSync(UserManager<ApplicationUser> userManager, ApplicationDbContext db, ILogger<LdapUserSync> logger)
{
    /// <param name="confirmation">Applied to a new account: when it accepted the terms and confirmed the privacy policy.</param>
    public async Task<ApplicationUser?> CreateOrUpdateAsync(LdapUserInfo info, LegalConfirmationTimes? confirmation = null)
    {
        var user = await userManager.FindByNameAsync(info.UserName);
        var isNew = user is null;
        user ??= new ApplicationUser { UserName = info.UserName, LoginMethod = LoginMethod.Ldap };

        if (!isNew && user.LoginMethod != LoginMethod.Ldap)
        {
            // A local account with the same name exists; do not take it over.
            logger.LogWarning("LDAP user {UserName} matches a local account that is not linked to LDAP.", info.UserName);
            return null;
        }

        user.FirstName = info.FirstName;
        user.LastName = info.LastName;
        if (string.IsNullOrWhiteSpace(info.Email))
        {
            user.Email = null;
        }
        else if (!string.Equals(info.Email, user.Email, StringComparison.OrdinalIgnoreCase)
                 && await UniqueEmailValidator.IsEmailTakenAsync(userManager, info.Email, user.Id))
        {
            // The sign-in still succeeds; the account keeps its stored email (none for a new account).
            logger.LogWarning("Email of LDAP user {UserName} not changed: the address belongs to another account.", info.UserName);
        }
        else
        {
            user.Email = info.Email;
        }

        user.EmailConfirmed = true; // the directory is trusted for this address
        if (isNew && confirmation is not null)
        {
            confirmation.ApplyTo(user);
        }

        var result = isNew ? await userManager.CreateAsync(user) : await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            logger.LogError("Could not save LDAP user {UserName}: {Errors}", info.UserName,
                string.Join(", ", result.Errors.Select(e => e.Description)));
            return null;
        }

        // Mapped attributes are overwritten on every sign-in; an empty directory value removes the stored value.
        if ((await UserAttributeStore.ApplyAsync(db, user.Id, info.Attributes)).Count > 0)
        {
            await db.SaveChangesAsync();
        }

        if (isNew)
        {
            logger.LogInformation("Created local account for LDAP user {UserName}.", info.UserName);
        }

        return user;
    }
}

/// <summary>Attributes mapped in <c>Ldap:AttributeMapping:Attributes</c> come from the directory for LDAP accounts.</summary>
public sealed class LdapAttributeSource(IOptionsMonitor<LdapOptions> options) : IUserAttributeSource
{
    public LoginMethod Method => LoginMethod.Ldap;

    /// <summary>Read on each access, like <see cref="LdapAuthenticator"/>, so mapping and read-only state follow a configuration reload together.</summary>
    public IReadOnlySet<string> Keys => options.CurrentValue.AttributeMapping.Attributes.Keys.ToHashSet(StringComparer.Ordinal);
}
