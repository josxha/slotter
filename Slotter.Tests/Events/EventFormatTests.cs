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
}
