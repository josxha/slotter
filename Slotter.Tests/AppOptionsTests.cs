using Slotter.Configuration;

namespace Slotter.Tests;

public class AppOptionsTests
{
    [Theory]
    [InlineData("https://slotter.example.org", "bookings/1", "https://slotter.example.org/bookings/1")]
    [InlineData("https://slotter.example.org/", "/bookings/1", "https://slotter.example.org/bookings/1")]
    [InlineData("https://example.org/slotter", "bookings/1?a=1", "https://example.org/slotter/bookings/1?a=1")]
    [InlineData("https://example.org/slotter/", "/account/login", "https://example.org/slotter/account/login")]
    public void Link_is_absolute_on_the_public_url(string publicUrl, string relative, string expected) =>
        Assert.Equal(expected, new AppOptions { PublicUrl = publicUrl }.Link(relative));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Link_without_public_url_throws(string publicUrl)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new AppOptions { PublicUrl = publicUrl }.Link("bookings/1"));
        Assert.Contains("App:PublicUrl", ex.Message);
    }
}
