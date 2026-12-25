using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Authentication;

/// <summary>
/// Sign-in manager that records sign-in events. Every successful sign-in (password, two-factor, LDAP, external provider)
/// ends in <see cref="SignInWithClaimsAsync"/>; failures and lockouts of password and two-factor sign-in are recorded
/// from the results. Passwords and codes are never recorded. Successful sign-ins set the account's last activity and, if it has
/// none, its preferred culture.
/// </summary>
public sealed class SlotterSignInManager(
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<ApplicationUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<ApplicationUser> confirmation,
    IEventRecorder events,
    Slotter.Users.AccountActivity activity,
    Slotter.Localization.PreferredCultures preferredCultures,
    IOptions<Slotter.Configuration.AccountOptions> accounts)
    : SignInManager<ApplicationUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    /// <summary>Authentication method passed by <c>Login.razor</c> for LDAP sign-ins.</summary>
    public const string LdapAuthenticationMethod = "ldap";

    private bool _refreshing;

    public override async Task SignInWithClaimsAsync(ApplicationUser user, AuthenticationProperties? authenticationProperties, IEnumerable<Claim> additionalClaims)
    {
        var claims = additionalClaims.ToList();
        await base.SignInWithClaimsAsync(user, authenticationProperties, claims);
        if (!_refreshing)
        {
            await RecordAsync(EventLevel.Information, EventTypes.Authentication.SignInSucceeded, user, user.UserName, MethodOf(claims));
            try
            {
                await activity.SignedInAsync(user.Id);
                // The request is still anonymous here, so this is the language chosen in the browser or sent by it.
                await preferredCultures.EnsureAsync(user.Id, System.Globalization.CultureInfo.CurrentUICulture);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // The sign-in already succeeded; tracking must not turn it into an error.
                Logger.LogWarning(e, "Could not record activity or preferred culture of account {UserId}.", user.Id);
            }
        }
    }

    /// <summary>Re-issues the cookie (e.g. after a profile change); not a sign-in event.</summary>
    public override async Task RefreshSignInAsync(ApplicationUser user)
    {
        _refreshing = true;
        try
        {
            await base.RefreshSignInAsync(user);
        }
        finally
        {
            _refreshing = false;
        }
    }

    /// <summary>Deactivated accounts cannot sign in with any method (password, two-factor, external provider).</summary>
    public override async Task<bool> CanSignInAsync(ApplicationUser user) =>
        !user.IsDeactivated && await base.CanSignInAsync(user);

    /// <summary>
    /// Cookie check: also rejects password accounts while <c>Accounts:AllowLocalSignIn</c> is false, so sessions from before the switch
    /// end at the next check.
    /// </summary>
    public override async Task<ApplicationUser?> ValidateSecurityStampAsync(ClaimsPrincipal? principal)
    {
        var user = await base.ValidateSecurityStampAsync(principal);
        return user is { LoginMethod: LoginMethod.Password } && !accounts.Value.AllowLocalSignIn ? null : user;
    }

    public override async Task<SignInResult> PasswordSignInAsync(ApplicationUser user, string password, bool isPersistent, bool lockoutOnFailure)
    {
        if (!accounts.Value.AllowLocalSignIn)
        {
            await RecordFailureAsync(SignInResult.Failed, user, SignInMethods.Local, SignInFailureReasons.LocalSignInDisabled);
            return SignInResult.Failed;
        }

        // Identity rejects deactivated accounts before the password check; reveal the deactivation only with the correct password.
        if (user.IsDeactivated && !await UserManager.CheckPasswordAsync(user, password))
        {
            await RecordFailureAsync(SignInResult.Failed, user, SignInMethods.Local, SignInFailureReasons.WrongPassword);
            return SignInResult.Failed;
        }

        var result = await base.PasswordSignInAsync(user, password, isPersistent, lockoutOnFailure);
        await RecordFailureAsync(result, user, SignInMethods.Local, SignInFailureReasons.WrongPassword);
        return result;
    }

    public override async Task<SignInResult> TwoFactorAuthenticatorSignInAsync(string code, bool isPersistent, bool rememberClient)
    {
        var user = await GetTwoFactorAuthenticationUserAsync();
        var result = await base.TwoFactorAuthenticatorSignInAsync(code, isPersistent, rememberClient);
        await RecordFailureAsync(result, user, SignInMethods.Local, SignInFailureReasons.WrongCode);
        return result;
    }

    public override async Task<SignInResult> TwoFactorRecoveryCodeSignInAsync(string recoveryCode)
    {
        var user = await GetTwoFactorAuthenticationUserAsync();
        var result = await base.TwoFactorRecoveryCodeSignInAsync(recoveryCode);
        await RecordFailureAsync(result, user, SignInMethods.Local, SignInFailureReasons.WrongCode);
        return result;
    }

    public override async Task<SignInResult> ExternalLoginSignInAsync(string loginProvider, string providerKey, bool isPersistent, bool bypassTwoFactor)
    {
        var result = await base.ExternalLoginSignInAsync(loginProvider, providerKey, isPersistent, bypassTwoFactor);
        if (result.IsNotAllowed && await UserManager.FindByLoginAsync(loginProvider, providerKey) is { IsDeactivated: true } deactivated)
        {
            await RecordAsync(EventLevel.Warning, EventTypes.Authentication.SignInFailed, deactivated, deactivated.UserName, MethodOfProvider(loginProvider),
                SignInFailureReasons.Deactivated);
        }
        else if (result.IsLockedOut)
        {
            var user = await UserManager.FindByLoginAsync(loginProvider, providerKey);
            await RecordAsync(EventLevel.Warning, EventTypes.Authentication.LockedOut, user, user?.UserName, MethodOfProvider(loginProvider));
        }

        return result;
    }

    /// <summary>Records a failed sign-in that happened before a user was found (unknown user, LDAP or OIDC rejection).</summary>
    public Task RecordSignInFailedAsync(string? userName, string method, string reason) =>
        RecordAsync(EventLevel.Warning, EventTypes.Authentication.SignInFailed, null, userName, method, reason);

    /// <summary>Records a lockout detected outside <see cref="PasswordSignInAsync"/> (e.g. LDAP sign-in of a locked account).</summary>
    public Task RecordLockedOutAsync(ApplicationUser user, string method) =>
        RecordAsync(EventLevel.Warning, EventTypes.Authentication.LockedOut, user, user.UserName, method);

    private Task RecordFailureAsync(SignInResult result, ApplicationUser? user, string method, string reason)
    {
        if (result.Succeeded || result.RequiresTwoFactor)
        {
            return Task.CompletedTask;
        }

        return result.IsLockedOut
            ? RecordAsync(EventLevel.Warning, EventTypes.Authentication.LockedOut, user, user?.UserName, method)
            : RecordAsync(EventLevel.Warning, EventTypes.Authentication.SignInFailed, user, user?.UserName, method,
                !result.IsNotAllowed ? reason
                : user?.IsDeactivated == true ? SignInFailureReasons.Deactivated
                : SignInFailureReasons.NotAllowed);
    }

    private Task RecordAsync(EventLevel level, string type, ApplicationUser? user, string? userName, string method, string? reason = null)
    {
        var details = new Dictionary<string, string> { [EventDetailKeys.Method] = method };
        if (userName is not null)
        {
            details[EventDetailKeys.UserName] = userName;
        }

        if (user is not null)
        {
            details[EventDetailKeys.UserId] = user.Id;
        }

        if (reason is not null)
        {
            details[EventDetailKeys.Reason] = reason;
        }

        // A successful sign-in is done by the user; failures have no authenticated actor.
        var actor = user is not null && type == EventTypes.Authentication.SignInSucceeded ? EventActor.From(user) : null;
        return events.RecordAsync(new EventRecord(level, EventCategory.Authentication, type, actor,
            user is null ? null : EventSubject.User(user), details));
    }

    /// <summary>
    /// Sign-in method from the claims Identity adds: <c>amr</c> = <c>pwd</c>/<c>mfa</c> for local accounts,
    /// <see cref="ClaimTypes.AuthenticationMethod"/> = <see cref="LdapAuthenticationMethod"/> or the external provider name.
    /// </summary>
    private static string MethodOf(IEnumerable<Claim> claims) =>
        claims.FirstOrDefault(c => c.Type == ClaimTypes.AuthenticationMethod)?.Value is { } method
            ? MethodOfProvider(method)
            : SignInMethods.Local;

    /// <summary>Event method for an authentication method or external login provider name.</summary>
    public static string MethodOfProvider(string provider) => provider switch
    {
        LdapAuthenticationMethod => SignInMethods.Ldap,
        OidcOptions.Scheme => SignInMethods.Oidc,
        _ => provider,
    };
}
