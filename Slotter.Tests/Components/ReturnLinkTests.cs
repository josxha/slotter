using Slotter.Components;

namespace Slotter.Tests.Components;

public class ReturnLinkTests
{
    [Fact]
    public void Calendar_view_is_appended_encoded() =>
        Assert.Equal("bookings/5?returnUrl=calendar%3Fdate%3D2030-01-14%26view%3Dweek",
            ReturnLink.With("bookings/5", "calendar?date=2030-01-14&view=week"));

    [Fact]
    public void Missing_return_page_keeps_the_link() => Assert.Equal("bookings/5", ReturnLink.With("bookings/5", null));

    [Fact]
    public void Local_return_page_replaces_the_fallback() => Assert.Equal("calendar?view=day", ReturnLink.Or("calendar?view=day", "bookings"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://example.org/")]
    [InlineData("//example.org")]
    [InlineData("/\\example.org")]
    [InlineData("\\\\example.org")]
    [InlineData("javascript:alert(1)")]
    [InlineData("\t//example.org")]
    [InlineData("calendar view")]
    public void Other_sites_and_odd_values_fall_back(string? returnUrl)
    {
        Assert.Equal("bookings", ReturnLink.Or(returnUrl, "bookings"));
        Assert.Equal("bookings/5", ReturnLink.With("bookings/5", returnUrl));
    }
}
