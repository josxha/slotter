using System.Globalization;
using Slotter.Data;

namespace Slotter.Localization;

/// <summary>Culture of an email to an account: preferred culture, then the culture stored with the data it concerns, then the request's, then English.</summary>
public static class EmailCulture
{
    /// <param name="stored">Culture stored with the booking, registration or waiting-list entry the email concerns, if any.</param>
    public static CultureInfo For(ApplicationUser recipient, string? stored = null) =>
        LocalizationExtensions.Supported(recipient.PreferredCulture)
        ?? LocalizationExtensions.Supported(stored)
        ?? LocalizationExtensions.Supported(CultureInfo.CurrentUICulture.Name)
        ?? CultureInfo.GetCultureInfo(LocalizationExtensions.DefaultCulture);
}
