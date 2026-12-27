using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Announcements;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.Email;
using Slotter.Events;
using Slotter.Localization;
using Slotter.Tests.Web;
using Microsoft.EntityFrameworkCore;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Translations of content through the app's services, run in the UI language of the scenario (English unless a step says
/// otherwise). The content language is set before the app starts. "jdoe" holds "Book resources".
/// </summary>
[Binding]
[Scope(Feature = "content-translations")]
public sealed class ContentTranslationsSteps(SlotterDriver driver, ServiceSteps service)
{
    private readonly Dictionary<string, string> _settings = new();
    private Exception? _startup;
    private string _ui = "en";
    private ResourceResult? _resourceResult;
    private AnnouncementResult? _announcementResult;
    private EventResult? _eventResult;
    private BookingResult? _bookingResult;
    private int? _event;
    private int? _template;
    private string? _shown;
    private List<string> _list = [];

    private static Dictionary<string, ContentTranslation> German(string? name, string? description = null) =>
        new() { ["de"] = new ContentTranslation(name, description) };

    private async Task<T> InUiAsync<T>(Func<Task<T>> action)
    {
        using var scope = CultureScope.Use(CultureInfo.GetCultureInfo(_ui));
        return await action();
    }

    private async Task JdoeAsync() => await driver.EnsureUserAsync("jdoe", Permissions.BookResources);

    private async Task<ResourceResult> SaveResourceAsync(string name, Dictionary<string, ContentTranslation> translations)
    {
        var id = await driver.CreateResourceAsync(name);
        var admin = await driver.AdministratorAsync();
        return await InUiAsync(() => driver.WithAsync<ResourceService, ResourceResult>(async s =>
        {
            var resource = (await s.GetAsync(id))!;
            resource.Translations = translations;
            return await s.SaveAsync(admin, resource);
        }));
    }

    private async Task<Dictionary<string, ContentTranslation>> ResourceTranslationsAsync(string name)
    {
        await using var db = await driver.DbAsync();
        return (await db.Resources.AsNoTracking().SingleAsync(r => r.Name == name)).Translations;
    }

    // --- Content language ---

    [Given(@"^the setting `App:ContentLanguage` is `(\w+)`$")]
    public void ContentLanguageSetting(string value) => _settings["App:ContentLanguage"] = value;

    [When(@"^the application starts$")]
    public void Starts()
    {
        using var app = new SlotterWebFactory(_settings);
        _startup = Record.Exception(() => app.Services);
    }

    [Then(@"^startup fails with a message naming `([\w:]+)`$")]
    public void StartupFails(string key)
    {
        Assert.NotNull(_startup);
        Assert.Contains(key, _startup.ToString());
    }

    [Given(@"^the content language is (English|German)$")]
    public void ContentLanguage(string language) => driver.Configure("App:ContentLanguage", SlotterDriver.CultureOf(language));

    [Given(@"^the UI language is German$")]
    public void UiGerman() => _ui = "de";

    // --- Translatable fields ---

    [When(@"^an authorized user saves the resource ""([^""]+)"" with the German name ""([^""]+)""$")]
    public async Task SaveResource(string name, string german) => _resourceResult = await SaveResourceAsync(name, German(german));

    [Given(@"^the resource ""([^""]+)"" has the German name ""([^""]+)""$")]
    public async Task ResourceWithGermanName(string name, string german) =>
        Assert.True((await SaveResourceAsync(name, German(german))).Succeeded);

    [Given(@"^the resource ""([^""]+)"" has no German name$")]
    public async Task ResourceWithoutGermanName(string name) => await driver.CreateResourceAsync(name);

    [Then(@"^the resource ""([^""]+)"" has the German name ""([^""]+)""$")]
    public async Task HasGermanName(string name, string german)
    {
        Assert.True(_resourceResult?.Succeeded ?? true, string.Join(", ", _resourceResult?.Errors.Select(e => e.Code) ?? []));
        Assert.Equal(german, (await ResourceTranslationsAsync(name))["de"].Name);
    }

    [When(@"^an authorized user saves an announcement with a German title of (\d+) characters$")]
    public async Task SaveAnnouncement(int length)
    {
        var admin = await driver.AdministratorAsync();
        var announcement = new Announcement
        {
            Title = "Closed on Friday", Text = "Details follow.", Audience = AnnouncementAudience.Everyone,
            Translations = German(new string('x', length)),
        };
        _announcementResult = await driver.WithAsync<AnnouncementService, AnnouncementResult>(s => s.SaveAsync(admin, announcement));
    }

    [Then(@"^the save is rejected with a message at the German title$")]
    public void RejectedAtGermanTitle()
    {
        Assert.False(_announcementResult!.Succeeded);
        Assert.Contains(_announcementResult.Errors, e => e.Field == TranslationRules.Key(AnnouncementFields.Title, "de"));
    }

    [When(@"^an authorized user saves an event with an empty name and the German name ""([^""]+)""$")]
    public async Task SaveEventWithoutName(string german)
    {
        var admin = await driver.AdministratorAsync();
        var input = new EventInput("", null, driver.Day(1, 14), driver.Day(1, 16), null, null, admin.UserId(), [])
        {
            Translations = German(german),
        };
        _eventResult = await driver.WithAsync<EventService, EventResult>(s => s.SaveAsync(admin, null, null, input, null));
    }

    [Then(@"^the save is rejected with a message at the name$")]
    public void RejectedAtName()
    {
        Assert.False(_eventResult!.Succeeded);
        Assert.Contains(_eventResult.Problems, p => p.Field == EventFields.Name);
    }

    // --- Shown language ---

    private async Task<int> CreateEventAsync(string name, string german, DateTime start, DateTime end, IReadOnlyList<EventResourceInput> resources,
        EventRegistrationInput? registration = null)
    {
        var admin = await driver.AdministratorAsync();
        var input = new EventInput(name, null, start, end, null, null, admin.UserId(), resources, registration) { Translations = German(german) };
        var result = await driver.WithAsync<EventService, EventResult>(s => s.SaveAsync(admin, null, null, input, null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    [Given(@"^the event ""([^""]+)"" has the German name ""([^""]+)""$")]
    public async Task EventWithGermanName(string name, string german) =>
        _event = await CreateEventAsync(name, german, driver.Day(1, 14), driver.Day(1, 16), [], new EventRegistrationInput(true));

    [When(@"^""jdoe"" opens the event$")]
    public async Task OpensEvent()
    {
        await JdoeAsync();
        var page = await InUiAsync(() => driver.WithAsync<EventRegistrationService, EventPageInfo?>(s => s.GetPageAsync(driver.Principal("jdoe"), _event!.Value)));
        _shown = page!.Name;
    }

    [Then(@"^the event is shown as ""([^""]+)""$")]
    public void EventShownAs(string name) => Assert.Equal(name, _shown);

    // --- Option display names ---

    private int? _option;

    [Given(@"^the option ""([^""]+)"" has the display name ""([^""]+)"" and the German display name ""([^""]+)""$")]
    public async Task OptionWithGermanDisplayName(string name, string displayName, string german)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(admin, new ResourceOption
        {
            Name = name, DisplayName = displayName, Translations = German(german), Values = [new ResourceOptionValue { Name = "PLA" }],
        }));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        _option = result.Id;
    }

    [Given(@"^""([^""]+)"" uses the option$")]
    public async Task UsesOption(string resource) =>
        await driver.CreateResourceAsync(resource, configure: r => r.Options = [new ResourceOptionAssignment { OptionId = _option!.Value }]);

    /// <summary>The booking page labels each option of the resource with its name in the UI language.</summary>
    [When(@"^""jdoe"" selects ""([^""]+)"" on the booking page$")]
    public async Task SelectsOnBookingPage(string resource)
    {
        await JdoeAsync();
        var loaded = await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(resource)));
        using var scope = CultureScope.Use(CultureInfo.GetCultureInfo(_ui));
        _shown = Assert.Single(loaded!.Options).Option!.LocalName();
    }

    [Then(@"^the option is shown as ""([^""]+)""$")]
    public void OptionShownAs(string name) => Assert.Equal(name, _shown);

    [When(@"^""jdoe"" opens the resource selection$")]
    public async Task OpensResourceSelection()
    {
        await JdoeAsync();
        var resources = await InUiAsync(() => driver.WithAsync<BookingService, List<BookableResource>>(s =>
            s.GetBookableResourcesAsync(driver.Principal("jdoe"))));
        _list = resources.Select(r => r.Name).ToList();
    }

    [Then(@"^the resource is shown as ""([^""]+)""$")]
    public void ResourceShownAs(string name) => Assert.Equal([name], _list);

    [Given(@"^the resource ""([^""]+)"" has the English name ""([^""]+)""$")]
    public async Task ResourceWithEnglishName(string name, string english)
    {
        var id = await driver.CreateResourceAsync(name, accessFor: null);
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<ResourceService, ResourceResult>(async s =>
        {
            var resource = (await s.GetAsync(id))!;
            resource.Translations = new() { ["en"] = new ContentTranslation(english) };
            return await s.SaveAsync(admin, resource);
        });
        Assert.True(result.Succeeded);
    }

    [Given(@"^""jdoe"" has the preferred language (English|German)$")]
    public async Task PreferredLanguage(string language)
    {
        await JdoeAsync();
        await driver.SetPreferredCultureAsync("jdoe", SlotterDriver.CultureOf(language));
    }

    private async Task BookAsync(string resource, DateTime start, DateTime end)
    {
        await JdoeAsync();
        var id = await driver.CreateResourceAsync(resource);
        var request = new BookingRequest(driver.User("jdoe").Id, start, end, id, []);
        _bookingResult = await InUiAsync(() => driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal("jdoe"), request)));
    }

    [When(@"^""jdoe"" books ""([^""]+)""$")]
    public async Task Books(string resource)
    {
        await BookAsync(resource, driver.Day(1, 13), driver.Day(1, 14));
        Assert.True(_bookingResult!.Succeeded, string.Join(", ", _bookingResult.Problems));
    }

    [Then(@"^the confirmation to ""jdoe"" names ""([^""]+)""$")]
    public void ConfirmationNames(string name)
    {
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == "jdoe@example.org" && m.Type == EmailTypes.BookingConfirmation);
        Assert.Contains(name, mail.TextBody);
    }

    [Given(@"^an event ""([^""]+)"" with the German name ""([^""]+)"" blocks all instances of ""([^""]+)"" Monday (\d\d):00–(\d\d):00$")]
    public async Task BlockingEvent(string name, string german, string resource, int from, int to)
    {
        var id = await driver.CreateResourceAsync(resource);
        await CreateEventAsync(name, german, driver.Day(0, from), driver.Day(0, to), [new EventResourceInput(id, EventResourceMode.Block, null)]);
    }

    [When(@"^""jdoe"" books ""([^""]+)"" Monday (\d\d):00–(\d\d):00$")]
    public async Task BooksMonday(string resource, int from, int to) => await BookAsync(resource, driver.Day(0, from), driver.Day(0, to));

    [Then(@"^the rejection names ""([^""]+)""$")]
    public void RejectionNames(string name)
    {
        Assert.False(_bookingResult!.Succeeded);
        Assert.Contains(_bookingResult.Problems, p => p.Reason == name);
    }

    // --- Stored texts ---

    [Then(@"^the event log contains ""resource created"" naming ""([^""]+)""$")]
    public async Task LogNames(string name) =>
        Assert.Contains(await service.EventLogAsync(), e => e.Contains("resource", StringComparison.OrdinalIgnoreCase)
            && e.Contains(name, StringComparison.Ordinal) && !e.Contains("Lasercutter", StringComparison.Ordinal));

    // --- Unique names ---

    [Then(@"^the save is rejected with the message that the name is already used at the German name$")]
    public void NameUsedInGerman()
    {
        Assert.False(_resourceResult!.Succeeded);
        Assert.Contains(_resourceResult.Errors, e => e.Code == ResourceIssueCodes.NameDuplicate && e.Field == TranslationRules.Key(ResourceFields.Name, "de"));
    }

    // --- Search ---

    [When(@"^an authorized user searches the resource list for ""([^""]+)""$")]
    public async Task SearchResources(string term)
    {
        var resources = await InUiAsync(() => driver.WithAsync<ResourceService, List<ResourceSummary>>(s => s.GetAllAsync()));
        _list = resources.Where(r => ListRows.Matches(term, r)).Select(r => r.Name).ToList();
    }

    [Then(@"^the list shows ""([^""]+)""$")]
    public void ListShows(string name) => Assert.Equal([name], _list);

    // --- Templates ---

    [Given(@"^the template ""([^""]+)"" has the German name ""([^""]+)""$")]
    public async Task TemplateWithGermanName(string name, string german)
    {
        var admin = await driver.AdministratorAsync();
        var input = new EventTemplateInput(name, null, 90, null, null, null, []) { Translations = German(german) };
        var result = await driver.WithAsync<EventTemplateService, EventResult>(s => s.SaveAsync(admin, null, input));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        _template = result.Id;
    }

    [When(@"^an authorized user creates an event from the template$")]
    public async Task EventFromTemplate()
    {
        var admin = await driver.AdministratorAsync();
        var template = await driver.WithAsync<EventTemplateService, EventTemplateSummary?>(s => s.GetAsync(admin, _template!.Value));
        var input = template!.NewEvent(driver.Day(1, 14), admin.UserId());
        _eventResult = await driver.WithAsync<EventService, EventResult>(s => s.SaveAsync(admin, null, null, input, null));
        Assert.True(_eventResult.Succeeded, string.Join(", ", _eventResult.Problems.Select(p => p.Code)));
    }

    [Then(@"^the event has the German name ""([^""]+)""$")]
    public async Task EventHasGermanName(string german)
    {
        await using var db = await driver.DbAsync();
        Assert.Equal(german, (await db.Events.AsNoTracking().SingleAsync(e => e.Id == _eventResult!.Id)).Translations["de"].Name);
    }
}
