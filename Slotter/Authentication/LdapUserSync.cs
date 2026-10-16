using Microsoft.AspNetCore.Identity;
using Slotter.Data;

namespace Slotter.Authentication;

/// <summary>
/// Creates or updates the local account for a user who signed in through LDAP.
/// </summary>
public sealed class LdapUserSync(UserManager<ApplicationUser> userManager, ILogger<LdapUserSync> logger)
{
    public async Task<ApplicationUser?> CreateOrUpdateAsync(LdapUserInfo info)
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
        user.Office = info.Office;
        user.Title = info.Title;
        user.PhoneNumber = info.PhoneNumber;
        user.Email = info.Email;
        user.EmailConfirmed = true; // the directory is trusted for this address

        var result = isNew ? await userManager.CreateAsync(user) : await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            logger.LogError("Could not save LDAP user {UserName}: {Errors}", info.UserName,
                string.Join(", ", result.Errors.Select(e => e.Description)));
            return null;
        }

        if (isNew)
        {
            logger.LogInformation("Created local account for LDAP user {UserName}.", info.UserName);
        }

        return user;
    }
}
