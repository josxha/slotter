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

/// <summary>Switches <see cref="CultureInfo.CurrentCulture"/> and <see cref="CultureInfo.CurrentUICulture"/> until disposed.</summary>
public readonly struct CultureScope : IDisposable
{
    private readonly CultureInfo _culture;
    private readonly CultureInfo _uiCulture;

    private CultureScope(CultureInfo culture)
    {
        (_culture, _uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
    }

    public static CultureScope Use(CultureInfo culture) => new(culture);

    public void Dispose() => (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (_culture, _uiCulture);
}
