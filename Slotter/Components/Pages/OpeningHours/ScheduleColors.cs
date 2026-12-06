using Slotter.OpeningHours;

namespace Slotter.Components.Pages.OpeningHours;

/// <summary>CSS classes and resource keys of <see cref="ScheduleColor"/> (classes in wwwroot/app.css).</summary>
public static class ScheduleColors
{
    public static string CssClass(ScheduleColor color) => $"oh-{color.ToString().ToLowerInvariant()}";

    public static string ResourceKey(ScheduleColor color) => $"OH_Color_{color}";
}
