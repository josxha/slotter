using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Slotter.Data;
using Slotter.Resources;

namespace Slotter.Authorization;

/// <summary>
/// User manager that makes the first account an administrator and keeps at least one administrator.
/// All account creation paths (registration, external login, LDAP) go through <see cref="CreateAsync(ApplicationUser)"/>.
/// </summary>
public sealed class SlotterUserManager(
    IUserStore<ApplicationUser> store,
    IOptions<IdentityOptions> optionsAccessor,
    IPasswordHasher<ApplicationUser> passwordHasher,
    IEnumerable<IUserValidator<ApplicationUser>> userValidators,
    IEnumerable<IPasswordValidator<ApplicationUser>> passwordValidators,
    ILookupNormalizer keyNormalizer,
    IdentityErrorDescriber errors,
    IServiceProvider services,
    ILogger<UserManager<ApplicationUser>> logger,
    IStringLocalizer<AppStrings> localizer)
    : UserManager<ApplicationUser>(store, optionsAccessor, passwordHasher, userValidators, passwordValidators, keyNormalizer, errors, services, logger)
{
    public override async Task<IdentityResult> CreateAsync(ApplicationUser user)
    {
        var result = await base.CreateAsync(user);
        if (!result.Succeeded || Users.Count() != 1)
        {
            return result;
        }

        var added = await AddToRoleAsync(user, Roles.Administrator);
        if (added.Succeeded)
        {
            Logger.LogInformation("First account {UserName} got role {Role}.", user.UserName, Roles.Administrator);
        }
        else
        {
            Logger.LogError("Adding role {Role} to first account {UserName} failed: {Errors}", Roles.Administrator, user.UserName,
                string.Join("; ", added.Errors.Select(e => e.Description)));
        }

        return result;
    }

    /// <summary>Rejects deleting the last member of <see cref="Roles.Administrator"/>.</summary>
    public override async Task<IdentityResult> DeleteAsync(ApplicationUser user)
    {
        if (await IsInRoleAsync(user, Roles.Administrator) && (await GetUsersInRoleAsync(Roles.Administrator)).Count <= 1)
        {
            return IdentityResult.Failed(new IdentityError
            {
                Code = RoleIssueCodes.LastAdministrator,
                Description = localizer[$"Role_Err_{RoleIssueCodes.LastAdministrator}"],
            });
        }

        return await base.DeleteAsync(user);
    }
}
