using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Bookings;
using Slotter.Resources;

namespace Slotter.Tests.Bookings;

public sealed class BookingFormatTests : IDisposable
{
    private static readonly DateTime Monday = new(2030, 1, 14);
    private readonly ServiceProvider _services;
    private readonly IStringLocalizer<AppStrings> _l;

    public BookingFormatTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLocalization();
        _services = services.BuildServiceProvider();
        _l = _services.GetRequiredService<IStringLocalizer<AppStrings>>();
    }

    public void Dispose() => _services.Dispose();

    [Fact]
    public void Booking_ending_at_midnight_shows_00_00() =>
        Assert.Equal("Montag, 4. Januar 2027, 22:00–00:00",
            In("de", () => BookingFormat.Interval(new DateTime(2027, 1, 4, 22, 0, 0), new DateTime(2027, 1, 5))));

    [Theory]
    [InlineData("de", 9, 0, 11, "14.01.2030 09:00–11:00")]
    [InlineData("de", 9, 1, 11, "14.01.2030 09:00 – 15.01.2030 11:00")]
    [InlineData("de", 22, 1, 0, "14.01.2030 22:00–00:00")]
    [InlineData("de", 22, 2, 0, "14.01.2030 22:00 – 16.01.2030 00:00")]
    [InlineData("en", 9, 0, 11, "1/14/2030 9:00 AM–11:00 AM")]
    [InlineData("en", 9, 1, 11, "1/14/2030 9:00 AM – 1/15/2030 11:00 AM")]
    public void Short_interval_adds_the_end_date_only_over_several_days(string culture, int startHour, int endDay, int endHour, string expected) =>
        Assert.Equal(expected, Normalize(In(culture,
            () => BookingFormat.ShortInterval(Monday.AddHours(startHour), Monday.AddDays(endDay).AddHours(endHour)))));

    [Theory]
    [InlineData("de", 2, "09:00–11:00")]
    [InlineData("de", 15, "09:00–00:00")]
    [InlineData("de", 48, "09:00 – Mi. 16.01. 09:00")]
    [InlineData("en", 2, "9:00 AM–11:00 AM")]
    [InlineData("en", 48, "9:00 AM – Wed 1/16 9:00 AM")]
    public void Start_time_shows_weekday_and_date_without_year_for_a_later_day(string culture, int hours, string expected) =>
        Assert.Equal(expected, Normalize(In(culture, () => BookingFormat.StartTime(Monday.AddHours(9), Monday.AddHours(9 + hours), _l))));

    [Theory]
    [InlineData("de", "dd.MM.")]
    [InlineData("en", "M/d")]
    [InlineData("en-GB", "dd/MM")]
    [InlineData("sv", "MM-dd")]
    [InlineData("hu", "MM. dd.")]
    public void Day_month_pattern_drops_the_year(string culture, string expected) =>
        Assert.Equal(expected, BookingFormat.DayMonthPattern(CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void Day_month_pattern_of_a_single_field_is_a_custom_format() =>
        Assert.Equal("%d", BookingFormat.DayMonthPattern(WithShortDate("yyyy d")));

    private static CultureInfo WithShortDate(string pattern)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortDatePattern = pattern;
        return culture;
    }

    /// <summary>ICU writes a narrow no-break space before AM/PM.</summary>
    private static string Normalize(string text) => text.Replace('\u202f', ' ');

    private static string In(string culture, Func<string> format)
    {
        var (previous, previousUi) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(culture);
        try
        {
            return format();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (previous, previousUi);
        }
    }
}
