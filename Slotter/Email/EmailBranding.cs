using Slotter.Branding;
using Slotter.Components.Layout;

namespace Slotter.Email;

/// <summary>Branding of rendered emails: <c>{ProductName}</c>, the colour of the action link and the image of <c>{Logo}</c>.</summary>
public sealed record EmailBranding(string Name, string PrimaryColor, string LogoUrl)
{
    /// <summary>Slotter's name, colour and logo path, for renders without settings.</summary>
    public static readonly EmailBranding Default = new("Slotter", SlotterTheme.DefaultPrimary, BrandingAssets.DefaultLogoPath);
}
