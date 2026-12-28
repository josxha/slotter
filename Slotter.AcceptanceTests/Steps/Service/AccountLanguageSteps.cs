using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Announcements;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.Events;
using Slotter.Localization;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Preferred language of accounts. Pages and sign-in go over HTTP with <see cref="AccountClient"/>; bookings, events, announcements
/// and invitations through the app's services, run in the UI language of the scenario (English unless a step says otherwise).
/// "assistant" holds "Book for others"; other users hold "Book resources". Bookings are of "Laser cutter" on Tuesday 13:00–14:00.
/// </summary>
[Binding]
[Scope(Feature = "account-language")]
public sealed class AccountLanguageSteps(SlotterDriver driver, ScenarioContext scenario) : IDisposable
{
    private readonly AccountClient _account = new(driver);
    private string _ui = "en";

    public void Dispose() => _account.Dispose();

    [BeforeScenario]
    public void ConfigureDirectory()
    {
        if (scenario.ScenarioInfo.Title == "First sign-in through the directory")
        {
            driver.Configure("Ldap:Enabled", "true");
            driver.Configure("Ldap:Host", "ldap.example.org");
            driver.Configure("Ldap:BaseDn", "dc=example,dc=org");
        }
    }

    private async Task UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, userName == "assistant"
                ? [Permissions.BookForOthers, Permissions.BookResources, Permissions.ManageEvents]
                : [Permissions.BookResources], act: false);
        }
    }

    /// <summary>Runs <paramref name="action"/> as a request in the scenario's UI language.</summary>
    private async Task InUiAsync(Func<Task> action)
    {
        using var scope = CultureScope.Use(CultureInfo.GetCultureInfo(_ui));
        await action();
    }

    private async Task SignInAsync(string userName, bool remember = false)
    {
        await driver.AdministratorAsync();
        _account.Headers.AcceptLanguage.Clear();
        _account.Headers.AcceptLanguage.ParseAdd(_ui);
        var outcome = await _account.SignInAsync(userName, SlotterDriver.Password, remember);
        Assert.True(outcome.SignedIn, $"Not signed in: {outcome.Status} {outcome.Location}");
    }

    private async Task BookAsync(string actor, string forUser)
    {
        await UserAsync(actor);
        await UserAsync(forUser);
        // Free, so the booking is confirmed when saved and gets reminders (payment-confirmation).
        var laser = await driver.CreateResourceAsync("Laser cutter", configure: r => r.Price = 0m);
        var request = new BookingRequest(driver.User(forUser).Id, driver.Day(1, 13), driver.Day(1, 14), laser, []);
        await InUiAsync(async () =>
        {
            var result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(actor), request));
            Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        });
    }

    private EmailMessage Mail(string userName, string type) =>
        Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == $"{userName}@example.org" && m.Type == type);

    // --- Preferred language ---

    [Given(@"^""(\w+)"" has no preferred language$")]
    public async Task NoPreferredLanguage(string userName)
    {
        await UserAsync(userName);
        await driver.SetPreferredCultureAsync(userName, null);
    }

    [Given(@"^""(\w+)"" has the preferred language (English|German)$")]
    public async Task PreferredLanguage(string userName, string language)
    {
        await UserAsync(userName);
        await driver.SetPreferredCultureAsync(userName, SlotterDriver.CultureOf(language));
    }

    [Given(@"^""(\w+)"" has the preferred language (English|German) and ""(\w+)"" has the preferred language (English|German)$")]
    public async Task TwoPreferredLanguages(string first, string firstLanguage, string second, string secondLanguage)
    {
        await PreferredLanguage(first, firstLanguage);
        await PreferredLanguage(second, secondLanguage);
    }

    [Given(@"^the UI language is German$")]
    public void UiGerman() => _ui = "de";

    [When(@"^""(\w+)"" chooses German in the language selection$")]
    public async Task ChoosesGerman(string userName)
    {
        await SignInAsync(userName);
        var response = await _account.GetAsync("/culture/set?culture=de&redirectUri=%2F");
        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
    }

    [Then(@"^the preferred language of ""([\w@.]+)"" is (English|German)$")]
    public async Task PreferredLanguageIs(string name, string language) =>
        Assert.Equal(SlotterDriver.CultureOf(language), await driver.PreferredCultureAsync(name));

    [When(@"^""(\w+)"" downloads the personal data$")]
    public async Task DownloadsPersonalData(string userName)
    {
        await SignInAsync(userName);
        var response = await _account.PostRawAsync("/account/manage/download-personal-data", "/account/manage/personal-data");
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        scenario["personal-data"] = JsonSerializer.Deserialize<Dictionary<string, string?>>(await response.Content.ReadAsStringAsync())!;
    }

    [Then(@"^the file contains the preferred language (English|German)$")]
    public void FileContainsLanguage(string language) =>
        Assert.Equal(SlotterDriver.CultureOf(language), scenario.Get<Dictionary<string, string?>>("personal-data")["PreferredCulture"]);

    // --- Sign-in ---

    [When(@"^""(\w+)"" signs in with the directory$")]
    public async Task SignsInWithDirectory(string userName)
    {
        await driver.MoveToDirectoryAsync(userName);
        await SignInAsync(userName);
    }

    [When(@"^a user registers as ""(\w+)""$")]
    public async Task Registers(string name)
    {
        await driver.AdministratorAsync();
        _account.Headers.AcceptLanguage.ParseAdd(_ui);
        var outcome = await _account.PostAsync("/account/register", "register", new()
        {
            ["Input.Email"] = $"{name}@example.org",
            ["Input.Password"] = SlotterDriver.Password,
            ["Input.ConfirmPassword"] = SlotterDriver.Password,
        });
        Assert.Equal(System.Net.HttpStatusCode.Redirect, outcome.Status);
    }

    [Given(@"^""(\w+)"" has no preferred language and stays signed in through ""remember me""$")]
    public async Task RememberedWithoutLanguage(string userName)
    {
        await UserAsync(userName);
        await SignInAsync(userName, remember: true);
        // As for accounts from before preferred languages.
        await driver.SetPreferredCultureAsync(userName, null);
    }

    [When(@"^""(\w+)"" opens a page$")]
    public async Task OpensPage(string userName)
    {
        _account.Headers.AcceptLanguage.Clear();
        _account.Headers.AcceptLanguage.ParseAdd(_ui);
        Assert.True((await _account.GetAsync("/")).IsSuccessStatusCode);
    }

    [When(@"^""(\w+)"" signs in$")]
    public Task SignsIn(string userName) => SignInAsync(userName);

    // --- Emails ---

    [When(@"^""(\w+)"" books ""Laser cutter"" for ""(\w+)""$")]
    public Task BooksFor(string actor, string forUser) => BookAsync(actor, forUser);

    [Then(@"^the confirmation to ""(\w+)"" is (English|German)$")]
    public void ConfirmationIn(string userName, string language) => EmailLanguage.Expect(Mail(userName, EmailTypes.BookingConfirmation), language);

    [When(@"^an authorized user creates an announcement for everyone with ""Send by email""$")]
    public async Task CreatesAnnouncement()
    {
        var admin = await driver.AdministratorAsync();
        var announcement = new Announcement { Title = "Closed on Friday", Text = "The lab is closed.", Audience = AnnouncementAudience.Everyone };
        await InUiAsync(async () =>
        {
            var result = await driver.WithAsync<AnnouncementService, AnnouncementResult>(s => s.SaveAsync(admin, announcement, new AnnouncementEmail()));
            Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        });
    }

    [Then(@"^""(\w+)"" receives the email in (English|German) and ""(\w+)"" in (English|German)$")]
    public void AnnouncementIn(string first, string firstLanguage, string second, string secondLanguage)
    {
        EmailLanguage.Expect(Mail(first, EmailTypes.Announcement), firstLanguage);
        EmailLanguage.Expect(Mail(second, EmailTypes.Announcement), secondLanguage);
    }

    [When(@"^""admin"" creates an event with responsible ""(\w+)""$")]
    public async Task CreatesEvent(string responsible)
    {
        await UserAsync(responsible);
        var laser = await driver.CreateResourceAsync("Laser cutter");
        var input = new EventInput("Laser cutter introduction", null, driver.Day(1, 13), driver.Day(1, 14), null, null,
            driver.User(responsible).Id, [new EventResourceInput(laser, EventResourceMode.Use, null)]);
        await InUiAsync(() => driver.CreateEventAsync(input));
    }

    [Then(@"^the email to ""(\w+)"" is (English|German)$")]
    public void EventEmailIn(string userName, string language) => EmailLanguage.Expect(Mail(userName, EmailTypes.EventAssigned), language);

    [When(@"^an authorized user creates ""(\w+)"" without a password and sends the invitation$")]
    public async Task CreatesWithInvitation(string userName)
    {
        var admin = await driver.AdministratorAsync();
        var input = new UserInput { UserName = userName, Email = $"{userName}@example.org", FirstName = "Ben", LastName = "Example" };
        await InUiAsync(async () =>
        {
            var result = await driver.WithAsync<UserAdminService, UserResult>(s => s.CreateAsync(admin, input, null));
            Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(i => i.Code)));
        });
    }

    [Then(@"^the invitation to ""(\w+)"" is (English|German)$")]
    public void InvitationIn(string userName, string language) => EmailLanguage.Expect(Mail(userName, EmailTypes.Invitation), language);

    [Given(@"^""(\w+)"" booked ""Laser cutter"" with German UI$")]
    public async Task BookedGerman(string userName)
    {
        _ui = "de";
        await BookAsync(userName, userName);
        _ui = "en";
    }

    [When(@"^the reminder is sent$")]
    public async Task ReminderSent()
    {
        driver.Server.SetLocal(driver.Day(0, 13));
        await driver.Server.Services.GetServices<IHostedService>().OfType<BookingReminderService>().Single().SendDueAsync();
    }

    [Then(@"^the reminder is (English|German)$")]
    public void ReminderIn(string language) => EmailLanguage.Expect(Assert.Single(driver.Server.Emails.Sent, m => m.Type == EmailTypes.BookingReminder), language);
}
