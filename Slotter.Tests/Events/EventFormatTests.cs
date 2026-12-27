using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Events;
using Slotter.Resources;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Events;

public sealed class EventFormatTests : IDisposable
{
    private readonly AccessControlFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Theory]
    [InlineData(null, "en", "No limit")]
    [InlineData(0, "en", "No places left")]
    [InlineData(1, "en", "1 free place")]
    [InlineData(2, "en", "2 free places")]
    [InlineData(1, "de", "1 Platz frei")]
    [InlineData(2, "de", "2 Plätze frei")]
    public void FreePlaces(int? free, string culture, string expected)
    {
        var ui = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new CultureInfo(culture);
            Assert.Equal(expected, EventFormat.FreePlaces(free, _f.Services.GetRequiredService<IStringLocalizer<AppStrings>>()));
        }
        finally
        {
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = ui;
        }
    }

    [Theory]
    [InlineData(1, EventLeadUnit.Days, "en", "1 day")]
    [InlineData(2, EventLeadUnit.Days, "en", "2 days")]
    [InlineData(1, EventLeadUnit.Hours, "de", "1 Stunde")]
    [InlineData(30, EventLeadUnit.Minutes, "de", "30 Minuten")]
    public void Lead(int amount, EventLeadUnit unit, string culture, string expected)
    {
        var ui = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new CultureInfo(culture);
            var l = _f.Services.GetRequiredService<IStringLocalizer<AppStrings>>();
            Assert.Equal(expected, EventFormat.Lead(new EventLead(amount, unit), l));
            Assert.Equal("Trainer ill", EventFormat.CancellationReason("Trainer ill", false, l));
            Assert.Equal(l["Event_MinimumNotReached"].Value, EventFormat.CancellationReason(null, true, l));
        }
        finally
        {
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = ui;
        }
    }
}
