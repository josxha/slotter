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

    [PersonalData]
    public string? Office { get; set; }

    [PersonalData]
    public string? Title { get; set; }

    /// <summary>Deactivated accounts cannot sign in; active sessions end at the next security stamp validation.</summary>
    public bool IsDeactivated { get; set; }

    /// <summary>Profile comes from an external directory or provider and is overwritten on sign-in; no local password.</summary>
    public bool HasExternalProfile => LoginMethod != LoginMethod.Password;
}
