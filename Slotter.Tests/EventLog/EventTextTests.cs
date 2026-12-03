using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Authorization;
using Slotter.EventLog;
using Slotter.Resources;

namespace Slotter.Tests.EventLog;

public sealed class EventTextTests : IDisposable
{
    private readonly ServiceProvider _services;
    private readonly IStringLocalizer<AppStrings> _l;
    private readonly CultureInfo _culture = CultureInfo.CurrentUICulture;

    public EventTextTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLocalization();
        _services = services.BuildServiceProvider();
        _l = _services.GetRequiredService<IStringLocalizer<AppStrings>>();
    }

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _culture;
        _services.Dispose();
    }

    private static EventLogEntry MemberAdded() => new()
    {
        Category = EventCategory.Roles, Type = EventTypes.Roles.MemberAdded, ActorName = "anna", SubjectName = "ben",
        Details = new() { [EventDetailKeys.Role] = "HiWi" },
    };

    [Theory]
    [InlineData("en", "anna added ben to role HiWi.")]
    [InlineData("de", "anna hat ben zur Rolle HiWi hinzugefügt.")]
    public void Template_is_filled_in_the_user_language(string culture, string expected)
    {
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        Assert.Equal(expected, EventText.Format(_l, MemberAdded()));
    }

    [Fact]
    public void Codes_are_localized()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("de");
        var entry = new EventLogEntry
        {
            Category = EventCategory.Authentication, Type = EventTypes.Authentication.SignInFailed,
            Details = new() { [EventDetailKeys.UserName] = "anna", [EventDetailKeys.Method] = SignInMethods.Local, [EventDetailKeys.Reason] = SignInFailureReasons.WrongPassword },
        };
        Assert.Equal("Anmeldung für anna fehlgeschlagen (lokal): falsches Passwort.", EventText.Format(_l, entry));
    }

    [Fact]
    public void Permission_lists_are_localized()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("de");
        Assert.Equal("Rollen verwalten, Ereignisprotokoll ansehen",
            EventText.FormatValue(_l, EventDetailKeys.AddedPermissions, $"{Permissions.ManageRoles}, {Permissions.ViewEventLog}"));
        Assert.Equal("Hinzugefügte Berechtigungen", EventText.Label(_l, EventDetailKeys.AddedPermissions));
    }

    [Fact]
    public void Unknown_type_and_missing_detail_fall_back()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        Assert.Equal("Roles.Unknown", EventText.Format(_l, new EventLogEntry { Category = EventCategory.Roles, Type = "Unknown" }));
        var entry = MemberAdded();
        entry.Details.Clear();
        Assert.Equal("anna added ben to role {Role}.", EventText.Format(_l, entry));
    }
}
