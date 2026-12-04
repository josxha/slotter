using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Configuration;
using Slotter.Email;
using Slotter.OpeningHours;

namespace Slotter.Tests;

public class ConfigurationTests
{
    private static ServiceProvider Build(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return new ServiceCollection().AddAppSettings(configuration).BuildServiceProvider();
    }

    [Fact]
    public void Defaults_bind()
    {
        using var sp = Build([]);
        Assert.Equal("Europe/Berlin", sp.GetRequiredService<IOptions<OpeningHoursOptions>>().Value.TimeZone);
    }

    [Fact]
    public void Sections_bind()
    {
        using var sp = Build(new()
        {
            ["OpeningHours:TimeZone"] = "Europe/Zurich",
        });
        Assert.Equal("Europe/Zurich", sp.GetRequiredService<IOptions<OpeningHoursOptions>>().Value.TimeZone);
    }

    [Fact]
    public void Unknown_time_zone_fails_validation()
    {
        using var sp = Build(new() { ["OpeningHours:TimeZone"] = "Mars/Olympus" });
        Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<OpeningHoursOptions>>().Value);
    }

    [Fact]
    public void Email_is_disabled_by_default()
    {
        using var sp = Build([]);
        var o = sp.GetRequiredService<IOptions<EmailOptions>>().Value;
        Assert.Equal((false, 587, SmtpSecurity.StartTls, 30), (o.Enabled, o.Port, o.Security, o.TimeoutSeconds));
    }

    [Theory]
    [InlineData("Email:Host", "", "Email:Host")]
    [InlineData("Email:FromAddress", "not-an-address", "Email:FromAddress")]
    [InlineData("Email:FromAddress", "", "Email:FromAddress")]
    [InlineData("Email:Port", "0", "Email:Port")]
    [InlineData("Email:TimeoutSeconds", "301", "Email:TimeoutSeconds")]
    [InlineData("App:PublicUrl", "", "App:PublicUrl")]
    [InlineData("Email:Security", "3", "Email:Security")]
    public void Invalid_email_settings_fail_validation(string key, string value, string expected)
    {
        var values = new Dictionary<string, string?>
        {
            ["Email:Enabled"] = "true",
            ["Email:Host"] = "smtp.example.com",
            ["Email:FromAddress"] = "slotter@example.com",
            ["Email:Security"] = "Ssl",
            ["App:PublicUrl"] = "https://slotter.example.org/",
            [key] = value,
        };
        using var sp = Build(values);
        var ex = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<EmailOptions>>().Value);
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Valid_email_settings_bind()
    {
        using var sp = Build(new()
        {
            ["Email:Enabled"] = "true",
            ["Email:Host"] = "smtp.example.com",
            ["Email:Port"] = "465",
            ["Email:Security"] = "Ssl",
            ["Email:FromAddress"] = "slotter@example.com",
            ["App:PublicUrl"] = "https://slotter.example.org/",
        });
        var o = sp.GetRequiredService<IOptions<EmailOptions>>().Value;
        Assert.Equal(("smtp.example.com", 465, SmtpSecurity.Ssl), (o.Host, o.Port, o.Security));
    }

    [Fact]
    public void Public_url_must_be_absolute()
    {
        using var sp = Build(new() { ["App:PublicUrl"] = "slotter.example.org" });
        var ex = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<AppOptions>>().Value);
        Assert.Contains("App:PublicUrl", ex.Message);
    }

    [Theory]
    [InlineData("XYZ")]
    [InlineData("€")]
    [InlineData("")]
    public void Currency_must_be_known_iso_code(string code)
    {
        using var sp = Build(new() { ["App:Currency"] = code });
        var ex = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<AppOptions>>().Value);
        Assert.Contains("App:Currency", ex.Message);
    }

    [Fact]
    public void Currency_defaults_to_eur_and_can_be_overridden()
    {
        using (var sp = Build([]))
        {
            Assert.Equal("EUR", sp.GetRequiredService<IOptions<AppOptions>>().Value.Currency);
        }

        using var chf = Build(new() { ["App:Currency"] = "CHF" });
        Assert.Equal("CHF", chf.GetRequiredService<IOptions<AppOptions>>().Value.Currency);
    }

    [Theory]
    [InlineData("de", "EUR", "1,50 €")]
    [InlineData("en", "EUR", "€1.50")]
    [InlineData("de", "USD", "1,50 $")]
    [InlineData("de", "CHF", "1,50 CHF")]
    public void Currency_format_uses_configured_symbol_and_culture_number_format(string culture, string code, string expected)
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(culture);
        try
        {
            Assert.Equal(expected, CurrencyFormat.Format(1.5m, code).Replace('\u00A0', ' '));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }
}
