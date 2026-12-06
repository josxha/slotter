using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Bookings;
using Slotter.Resources;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Bookings;

public sealed class ReminderLeadTests : IDisposable
{
    private readonly AccessControlFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Theory]
    [InlineData(1440, "en", "1 day")]
    [InlineData(2880, "en", "2 days")]
    [InlineData(90, "en", "1 hour 30 minutes")]
    [InlineData(1501, "en", "1 day 1 hour 1 minute")]
    [InlineData(1440, "de", "1 Tag")]
    [InlineData(150, "de", "2 Stunden 30 Minuten")]
    public void Text(int minutes, string culture, string expected)
    {
        var ui = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new CultureInfo(culture);
            Assert.Equal(expected, ReminderLead.Text(minutes, _f.Services.GetRequiredService<IStringLocalizer<AppStrings>>()));
        }
        finally
        {
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = ui;
        }
    }
}
