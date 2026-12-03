namespace Slotter.OpeningHours;

/// <summary>The "OpeningHours" section.</summary>
public sealed class OpeningHoursOptions
{
    public const string SectionName = "OpeningHours";

    /// <summary>System time zone (IANA id) in which all opening hours are interpreted (FR-021).</summary>
    public string TimeZone { get; set; } = "Europe/Berlin";

    public DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(TimeZone)).DateTime);
}
