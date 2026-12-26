namespace Slotter.Calendar;

/// <summary>Calendar subscription settings, bound from the "CalendarFeeds" configuration section.</summary>
public sealed class CalendarFeedOptions
{
    public const string SectionName = "CalendarFeeds";

    /// <summary>Whether users may create subscription links and feeds answer. Off keeps the links; they work again when turned on.</summary>
    public bool Enabled { get; set; } = true;
}
