using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Email;
using Slotter.Resources;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Email;

public sealed class EmailPlaceholdersTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private readonly CultureInfo _culture = CultureInfo.CurrentUICulture;

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _culture;
        _f.Dispose();
    }

    public static TheoryData<string> Cultures => new(Slotter.Localization.LocalizationExtensions.SupportedCultures);

    [Fact]
    public void Every_email_type_is_in_exactly_one_group()
    {
        var types = typeof(EmailTypes).GetFields().Select(f => (string)f.GetValue(null)!).Order();

        Assert.Equal(types, EmailPlaceholders.AllTypes.Order());
        Assert.Equal(EmailPlaceholders.AllTypes.Count(), EmailPlaceholders.AllTypes.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Defaults_use_only_offered_placeholders_and_contain_required_ones(string culture)
    {
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        var l = _f.Services.GetRequiredService<IStringLocalizer<AppStrings>>();
        foreach (var type in EmailPlaceholders.AllTypes)
        {
            var template = EmailTemplateService.Default(l, type);
            var (_, issues) = EmailTemplateService.Validate(type, new EmailTemplateInput(template.Subject, template.BodyHtml, template.ActionLabel));
            Assert.True(issues.Count == 0, $"{culture} {type}: {string.Join(", ", issues)}");
        }
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Types_groups_and_placeholders_have_texts(string culture)
    {
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        var l = _f.Services.GetRequiredService<IStringLocalizer<AppStrings>>();
        var keys = EmailPlaceholders.Groups.Select(g => $"EmailGroup_{g.Key}")
            .Concat(EmailPlaceholders.AllTypes.SelectMany(t => new[] { $"EmailType_{t}", $"EmailType_{t}_Description" }))
            .Concat(EmailPlaceholders.AllTypes.SelectMany(EmailPlaceholders.For).Select(p => p.Name).Distinct()
                .SelectMany(p => EmailPlaceholders.IsBranding(p) ? [$"EmailPlaceholder_{p}"] : new[] { $"EmailPlaceholder_{p}", $"EmailPlaceholder_{p}_Example" }));
        Assert.All(keys, k => Assert.False(l[k].ResourceNotFound, k));
    }

    [Fact]
    public void Account_booking_event_and_announcement_placeholders()
    {
        string[] Names(string type) => EmailPlaceholders.For(type).Select(p => p.Name).ToArray();

        Assert.Equal(["RecipientName", "ProductName", "Logo", "UserName"], Names(EmailTypes.Invitation));
        Assert.Equal(["RecipientName", "ProductName", "Logo", "UserName", "Code"], Names(EmailTypes.PasswordResetCode));
        Assert.True(EmailPlaceholders.For(EmailTypes.PasswordResetCode).Single(p => p.Name == "Code").Required);
        Assert.Equal(["RecipientName", "ProductName", "Logo", "Interval", "Details"], Names(EmailTypes.BookingReminder));
        Assert.Equal(["RecipientName", "ProductName", "Logo", "EventName", "Interval", "Details"], Names(EmailTypes.EventRegistrationRemoved));
        Assert.Equal(["RecipientName", "ProductName", "Logo", "Title", "Text", "Visible"], Names(EmailTypes.Announcement));
        Assert.True(EmailPlaceholders.For(EmailTypes.Invitation).Single(p => p.Name == "Logo").BodyOnly);
        Assert.Throws<ArgumentOutOfRangeException>(() => EmailPlaceholders.For("Nope"));
    }

    [Fact]
    public void Slugs_map_to_types()
    {
        Assert.Equal("booking-confirmation", EmailPlaceholders.Slug(EmailTypes.BookingConfirmation));
        Assert.Equal(EmailTypes.PasswordResetCode, EmailPlaceholders.TypeOfSlug("password-reset-code"));
        Assert.Null(EmailPlaceholders.TypeOfSlug("nope"));
    }
}
