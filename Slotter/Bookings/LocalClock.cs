using Microsoft.Extensions.Options;
using Slotter.OpeningHours;

namespace Slotter.Bookings;

/// <summary>Current wall-clock time in the installation time zone (<see cref="OpeningHoursOptions.TimeZone"/>).</summary>
public sealed class LocalClock(TimeProvider time, IOptions<OpeningHoursOptions> options)
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);

    public TimeZoneInfo Zone => _zone;

    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(UtcNow, _zone);

    /// <summary>A UTC time in the configured time zone.</summary>
    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _zone);
}
