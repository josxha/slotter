using MudBlazor;

namespace Slotter.Components.Layout;

/// <summary>
/// Slotter color template. See specs/002-branding-passkey-removal/research.md for the mapping.
/// </summary>
public static class SlotterTheme
{
    private const string BlueViolet = "#5365D9"; // Primary: buttons, links, selected navigation, booking actions
    private const string DeepInk = "#343044"; // Text: headings, body text
    private const string WarmCream = "#FAF8F5"; // Background: page background, soft surfaces
    private const string Oat = "#E9E5DF"; // Surface: subtle panels, dividers, muted areas
    private const string OtterBrown = "#A96F4D"; // Brand: mascot accents, decorative details
    private const string SoftForest = "#3D8065"; // Success: confirmed bookings, completed actions

    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = BlueViolet,
            PrimaryContrastText = Colors.Shades.White,
            Secondary = OtterBrown,
            SecondaryContrastText = Colors.Shades.White,
            Tertiary = OtterBrown,
            TertiaryContrastText = Colors.Shades.White,
            Success = SoftForest,
            SuccessContrastText = Colors.Shades.White,

            TextPrimary = DeepInk,
            TextSecondary = "rgba(52,48,68,0.7)",
            TextDisabled = "rgba(52,48,68,0.38)",
            ActionDefault = DeepInk,

            Background = WarmCream,
            AppbarBackground = WarmCream,
            AppbarText = DeepInk,
            DrawerBackground = WarmCream,
            DrawerText = DeepInk,
            DrawerIcon = DeepInk,

            Surface = Oat,
            BackgroundGray = Oat,
            Divider = Oat,
            DividerLight = Oat,
            TableStriped = Oat
        }
    };
}
