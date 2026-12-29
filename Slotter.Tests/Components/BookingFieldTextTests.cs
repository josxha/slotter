using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookables;
using Slotter.Resources;

namespace Slotter.Tests.Components;

public sealed class BookingFieldTextTests
{
    [Theory]
    [InlineData(BookingFieldPhase.Booking, "When booking")]
    [InlineData(BookingFieldPhase.HandOver, "Hand-over")]
    [InlineData(BookingFieldPhase.Feedback, "As feedback (Staff)")]
    public void Phase_names_each_phase(BookingFieldPhase phase, string expected)
    {
        var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var culture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        try
        {
            var l = services.GetRequiredService<IStringLocalizer<AppStrings>>();
            Assert.Equal(expected, BookingFieldText.Phase(phase, BookingFieldFilledBy.Staff, l));
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }
}
