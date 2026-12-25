using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Slotter.Data;

// Add profile data for application users by adding properties to the ApplicationUser class
public class ApplicationUser : IdentityUser
{
    /// <summary>How the user signs in. LDAP accounts have their profile refreshed on every sign-in.</summary>
    public LoginMethod LoginMethod { get; set; } = LoginMethod.Password;

    [PersonalData]
    public string? FirstName { get; set; }

    [PersonalData]
    public string? LastName { get; set; }

    /// <summary>Deactivated accounts cannot sign in; active sessions end at the next security stamp validation.</summary>
    public bool IsDeactivated { get; set; }

    /// <summary>UTC. Accounts created before activity tracking carry the date of that change.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC time of the last sign-in or request; null if the account was never active since tracking started.</summary>
    public DateTime? LastActivityAt { get; set; }

    /// <summary>UTC time the account accepted the terms of use when it was created; null if none were configured then.</summary>
    [PersonalData]
    public DateTime? TermsAcceptedAt { get; set; }

    /// <summary>UTC time the account confirmed having read the privacy policy when it was created; null if none was configured then.</summary>
    [PersonalData]
    public DateTime? PrivacyPolicyConfirmedAt { get; set; }

    /// <summary>Secret token of the calendar subscription link (<c>/calendar/{token}.ics</c>); null without a link.</summary>
    [MaxLength(CalendarFeedTokenMaxLength)]
    public string? CalendarFeedToken { get; set; }

    /// <summary>
    /// UI language for pages while signed in and for emails to the account (one of <c>LocalizationExtensions.SupportedCultures</c>);
    /// null until the account registers, signs in or chooses a language.
    /// </summary>
    [PersonalData]
    [MaxLength(PreferredCultureMaxLength)]
    public string? PreferredCulture { get; set; }

    /// <summary>Profile comes from an external directory or provider and is overwritten on sign-in; no local password.</summary>
    public bool HasExternalProfile => LoginMethod != LoginMethod.Password;

    public const int CalendarFeedTokenMaxLength = 64;

    public const int PreferredCultureMaxLength = 16;
}
