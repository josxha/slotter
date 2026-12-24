using MudBlazor;

namespace Slotter.Components.Layout;

/// <summary>
/// Slotter colours: white background, neutral greys, one blue for actions and the selected navigation entry.
/// Calendar entries mix these colours with white (BookingCalendar.razor.css); schedule colours are in wwwroot/app.css.
/// Operators may replace the primary colour (App:PrimaryColor, see <see cref="Create"/>).
/// </summary>
public static class SlotterTheme
{
    /// <summary>Primary colour without App:PrimaryColor: buttons, links, selected navigation.</summary>
    public const string DefaultPrimary = "#1C6DD0";
    private const string Ink = "#1F2933"; // Text: headings, body text
    private const string Slate = "#52606D"; // Secondary: selected filter chips, secondary actions
    private const string White = "#FFFFFF"; // Background, app bar, drawer, surfaces
    private const string Mist = "#F4F5F7"; // Muted areas, striped rows
    private const string Line = "#E1E4E8"; // Dividers, borders
    private const string Green = "#2F855A"; // Success
    private const string Red = "#C53030"; // Error
    private const string Amber = "#975A16"; // Warning (white text 5.4:1)

    /// <summary>The default theme.</summary>
    public static readonly MudTheme Theme = Create(DefaultPrimary);

    /// <summary>The theme with <paramref name="primary"/> (<c>#RRGGBB</c>, contrast to white at least 4.5:1) as primary colour.</summary>
    public static MudTheme Create(string primary) => new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = primary,
            PrimaryContrastText = Colors.Shades.White,
            Secondary = Slate,
            SecondaryContrastText = Colors.Shades.White,
            Tertiary = Slate,
            TertiaryContrastText = Colors.Shades.White,
            Success = Green,
            SuccessContrastText = Colors.Shades.White,
            Error = Red,
            ErrorContrastText = Colors.Shades.White,
            Warning = Amber,
            WarningContrastText = Colors.Shades.White,

            TextPrimary = Ink,
            TextSecondary = "rgba(31,41,51,0.68)",
            TextDisabled = "rgba(31,41,51,0.38)",
            ActionDefault = Ink,

            Background = White,
            AppbarBackground = White,
            AppbarText = Ink,
            DrawerBackground = White,
            DrawerText = Ink,
            DrawerIcon = Ink,

            Surface = White,
            BackgroundGray = Mist,
            LinesDefault = Line,
            TableLines = Line,
            Divider = Line,
            DividerLight = Line,
            TableStriped = Mist
        }
    };
}
