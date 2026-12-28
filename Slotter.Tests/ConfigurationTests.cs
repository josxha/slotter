using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Authentication;
using Slotter.Bookings;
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
    public void Calendar_feeds_are_on_by_default_and_can_be_turned_off()
    {
        using var on = Build([]);
        Assert.True(on.GetRequiredService<IOptions<Slotter.Calendar.CalendarFeedOptions>>().Value.Enabled);
        using var off = Build(new() { ["CalendarFeeds:Enabled"] = "false" });
        Assert.False(off.GetRequiredService<IOptions<Slotter.Calendar.CalendarFeedOptions>>().Value.Enabled);
    }

    [Fact]
    public void Registration_is_allowed_by_default()
    {
        using var sp = Build([]);
        Assert.True(sp.GetRequiredService<IOptions<AccountOptions>>().Value.AllowRegistration);
    }

    [Fact]
    public void Registration_setting_binds()
    {
        using var sp = Build(new() { ["Accounts:AllowRegistration"] = "false" });
        Assert.False(sp.GetRequiredService<IOptions<AccountOptions>>().Value.AllowRegistration);
    }

    [Fact]
    public void Local_sign_in_is_allowed_by_default()
    {
        using var sp = Build([]);
        Assert.True(sp.GetRequiredService<IOptions<AccountOptions>>().Value.AllowLocalSignIn);
    }

    [Fact]
    public void Local_sign_in_off_turns_off_registration()
    {
        var options = new AccountOptions { AllowLocalSignIn = false };
        Assert.True(options.AllowRegistration);
        Assert.False(options.RegistrationAllowed);
    }

    [Fact]
    public void Local_sign_in_off_without_oidc_or_ldap_fails_validation()
    {
        using var sp = Build(new() { ["Accounts:AllowLocalSignIn"] = "false" });
        var e = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<AccountOptions>>().Value);
        Assert.Contains("Accounts:AllowLocalSignIn", e.Message);
    }

    [Theory]
    [InlineData("Oidc")]
    [InlineData("Ldap")]
    public void Local_sign_in_off_with_another_method_is_valid(string method)
    {
        using var sp = Build(new()
        {
            ["Accounts:AllowLocalSignIn"] = "false",
            [$"{method}:Enabled"] = "true",
            ["Oidc:Authority"] = "https://idp.example.org",
            ["Oidc:ClientId"] = "slotter",
            ["Ldap:Host"] = "ldap.example.org",
            ["Ldap:BaseDn"] = "dc=example,dc=org",
        });
        Assert.False(sp.GetRequiredService<IOptions<AccountOptions>>().Value.AllowLocalSignIn);
    }

    [Fact]
    public void Unknown_time_zone_fails_validation()
    {
        using var sp = Build(new() { ["OpeningHours:TimeZone"] = "Mars/Olympus" });
        Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<OpeningHoursOptions>>().Value);
    }

    [Fact]
    public void Payment_deadline_defaults_to_24_hours_binds_and_must_be_positive()
    {
        using var defaults = Build([]);
        Assert.Equal(TimeSpan.FromHours(24), defaults.GetRequiredService<IOptions<Slotter.Payments.PaymentOptions>>().Value.Deadline);
        using var two = Build(new() { ["Payments:Deadline"] = "02:00:00" });
        Assert.Equal(TimeSpan.FromHours(2), two.GetRequiredService<IOptions<Slotter.Payments.PaymentOptions>>().Value.Deadline);
        using var zero = Build(new() { ["Payments:Deadline"] = "00:00:00" });
        Assert.Throws<OptionsValidationException>(() => zero.GetRequiredService<IOptions<Slotter.Payments.PaymentOptions>>().Value);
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

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Name_must_not_be_empty(string name)
    {
        using var sp = Build(new() { ["App:Name"] = name });
        var ex = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<AppOptions>>().Value);
        Assert.Contains("App:Name", ex.Message);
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

    [Fact]
    public void Oidc_is_disabled_by_default_and_passes_without_settings()
    {
        using var sp = Build([]);
        var o = sp.GetRequiredService<IOptions<OidcOptions>>().Value;
        Assert.False(o.Enabled);
        Assert.Equal(["openid", "profile", "email"], o.EffectiveScopes);
        Assert.Equal(("preferred_username", "email", "given_name", "family_name"),
            (o.ClaimMapping.UserName, o.ClaimMapping.Email, o.ClaimMapping.FirstName, o.ClaimMapping.LastName));
    }

    [Theory]
    [InlineData("Oidc:Authority", "", "Oidc:Authority")]
    [InlineData("Oidc:Authority", "idp.example.org", "Oidc:Authority")]
    [InlineData("Oidc:ClientId", "", "Oidc:ClientId")]
    [InlineData("Oidc:Scopes:0", "profile", "Oidc:Scopes")]
    public void Invalid_oidc_settings_fail_validation(string key, string value, string expected)
    {
        var values = new Dictionary<string, string?>
        {
            ["Oidc:Enabled"] = "true",
            ["Oidc:Authority"] = "https://idp.example.org",
            ["Oidc:ClientId"] = "slotter",
            [key] = value,
        };
        using var sp = Build(values);
        var ex = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<OidcOptions>>().Value);
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Valid_oidc_settings_bind()
    {
        using var sp = Build(new()
        {
            ["Oidc:Enabled"] = "true",
            ["Oidc:Authority"] = "https://idp.example.org",
            ["Oidc:ClientId"] = "slotter",
            ["Oidc:Scopes:0"] = "openid",
            ["Oidc:Scopes:1"] = "email",
            ["Oidc:ClaimMapping:UserName"] = "uid",
        });
        var o = sp.GetRequiredService<IOptions<OidcOptions>>().Value;
        Assert.Equal(["openid", "email"], o.EffectiveScopes);
        Assert.Equal("uid", o.ClaimMapping.UserName);
    }

    [Fact]
    public void Oidc_attribute_mapping_must_use_defined_attributes()
    {
        using var sp = Build(new()
        {
            ["Users:Attributes:0:Key"] = "student-number",
            ["Users:Attributes:0:Label"] = "Student number",
            ["Oidc:ClaimMapping:Attributes:student-number"] = "student_id",
            ["Oidc:ClaimMapping:Attributes:unknown"] = "x",
        });

        var ex = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<OidcOptions>>().Value);
        Assert.Contains("Oidc:ClaimMapping:Attributes", ex.Message);
    }

    [Fact]
    public void Booking_attributes_bind_with_lower_case_types()
    {
        using var sp = Build(new()
        {
            ["Bookings:ReminderLeadMinutes"] = "60",
            ["Bookings:Attributes:0:Key"] = "terms",
            ["Bookings:Attributes:0:Label"] = "I accept the terms of use",
            ["Bookings:Attributes:0:Labels:de"] = "Ich akzeptiere die Nutzungsbedingungen",
            ["Bookings:Attributes:0:Type"] = "checkbox",
            ["Bookings:Attributes:0:Required"] = "true",
            ["Bookings:Attributes:0:Url"] = "https://example.org/lab-rules",
            ["Bookings:Attributes:1:Key"] = "paid-via",
            ["Bookings:Attributes:1:Label"] = "Paid via",
            ["Bookings:Attributes:1:Type"] = "select",
            ["Bookings:Attributes:1:Choices:0:Value"] = "print-account",
            ["Bookings:Attributes:1:Choices:0:Label"] = "Print account",
        });
        var o = sp.GetRequiredService<IOptions<BookingsOptions>>().Value;
        Assert.Equal(60, o.ReminderLeadMinutes);
        Assert.Equal([BookingAttributeType.Checkbox, BookingAttributeType.Select], o.Attributes.Select(a => a.Type));
        Assert.Equal("Ich akzeptiere die Nutzungsbedingungen", o.Attributes[0].LabelFor(new System.Globalization.CultureInfo("de-DE")));
        Assert.Equal("Print account", o.Attributes[1].Choices.Single().LabelFor(new System.Globalization.CultureInfo("de")));
    }

    [Theory]
    [InlineData("Key", "Paid via", "\"Paid via\" must match")]
    [InlineData("Url", "ftp://example.org", "Url of \"paid-via\"")]
    [InlineData("Choices:0:Value", "", "every choice of \"paid-via\"")]
    [InlineData("Type", "select", "select \"paid-via\" needs at least one choice")]
    public void Invalid_booking_attributes_fail_naming_the_attribute(string key, string value, string expected)
    {
        var values = new Dictionary<string, string?>
        {
            ["Bookings:Attributes:0:Key"] = "paid-via",
            ["Bookings:Attributes:0:Label"] = "Paid via",
            ["Bookings:Attributes:0:Type"] = "select",
            ["Bookings:Attributes:0:Choices:0:Value"] = "cost-center",
        };
        if (expected.Contains("needs at least one choice"))
        {
            values.Remove("Bookings:Attributes:0:Choices:0:Value");
        }

        values[$"Bookings:Attributes:0:{key}"] = value;
        using var sp = Build(values);
        var ex = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<BookingsOptions>>().Value);
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Duplicate_booking_attribute_key_and_negative_lead_time_fail()
    {
        using var sp = Build(new()
        {
            ["Bookings:ReminderLeadMinutes"] = "-1",
            ["Bookings:Attributes:0:Key"] = "terms",
            ["Bookings:Attributes:0:Label"] = "Terms",
            ["Bookings:Attributes:1:Key"] = "terms",
            ["Bookings:Attributes:1:Label"] = "Terms again",
        });
        var ex = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<BookingsOptions>>().Value);
        Assert.Contains("Bookings:ReminderLeadMinutes", ex.Message);
        Assert.Contains("\"terms\" is defined more than once", ex.Message);
    }
}
