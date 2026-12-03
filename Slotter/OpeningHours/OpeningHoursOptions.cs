namespace Slotter.OpeningHours;

/// <summary>
/// Opening hours settings, bound from the "OpeningHours" configuration section.
/// </summary>
public sealed class OpeningHoursOptions
{
    public const string SectionName = "OpeningHours";

    /// <summary>IANA time zone in which all opening hours are local wall-clock times.</summary>
    public string TimeZone { get; set; } = "Europe/Berlin";
}
