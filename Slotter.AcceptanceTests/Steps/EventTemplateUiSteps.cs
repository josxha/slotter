using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookings;
using Slotter.Events;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Event template pages. Templates a step arranges use "Laser cutter" and are saved by the administrator. "Monday" is the coming Monday
/// (today if it is Monday), other weekdays follow it.
/// </summary>
[Binding]
[Scope(Feature = "event-template-management-ui")]
public sealed class EventTemplateUiSteps(SlotterDriver driver)
{
    private const string Laser = "Laser cutter";
    private int? _eventId;
    private string? _question;

    private async Task<int> TemplateAsync(string name, int duration = 60)
    {
        var laser = await driver.CreateResourceAsync(Laser);
        var input = new EventTemplateInput(name, null, duration, null, null, null, [new EventResourceInput(laser, EventResourceMode.Use, null)], null);
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<EventTemplateService, EventResult>(s => s.SaveAsync(admin, null, input));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    private async Task<List<EventTemplateSummary>> TemplatesAsync()
    {
        var admin = await driver.AdministratorAsync();
        return (await driver.WithAsync<EventTemplateService, List<EventTemplateSummary>?>(s => s.GetAllAsync(admin)))!;
    }

    private static ILocator Rows(IPage page) => page.Locator("[data-testid=templates] tbody tr");

    private string Duration(int minutes) => driver.Text(minutes % 60 == 0 ? "Duration_Hours_Other" : "Duration_Minutes_Other",
        minutes % 60 == 0 ? minutes / 60 : minutes);

    private DateTime WeekDay(string day, string time)
    {
        var monday = ((int)DayOfWeek.Monday - (int)driver.Server.Today.DayOfWeek + 7) % 7;
        var offset = ((int)Enum.Parse<DayOfWeek>(day) - (int)DayOfWeek.Monday + 7) % 7;
        return driver.Day(monday + offset, 0) + TimeSpan.Parse(time);
    }

    private async Task SaveAsync(IPage page)
    {
        await page.GetByTestId("save").ClickAsync();
        await Expect(page.GetByText(driver.Text("EventTemplate_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/events/templates$"));
    }

    private ILocator NameField(IPage page) => page.GetByLabel(driver.Text("Event_Field_Name"), new() { Exact = true });

    [When(@"^the user opens the view ""Manage"" of the events and chooses ""Event templates""$")]
    public async Task OpenFromEvents()
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync("/events?tab=manage");
        await page.GetByTestId("event-templates").ClickAsync();
    }

    [Then(@"^the event template list is shown$")]
    public async Task ListShown()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/events/templates$"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = driver.Text("EventTemplate_List_Title") })).ToBeVisibleAsync();
    }

    [Given(@"^templates ""([^""]+)"" and ""([^""]+)""$")]
    public async Task Templates(string first, string second)
    {
        await TemplateAsync(first);
        await TemplateAsync(second);
    }

    [Given(@"^the template ""([^""]+)""$")]
    public async Task Template(string name) => await TemplateAsync(name);

    [Given(@"^the template ""([^""]+)"" with duration (\d+) minutes$")]
    public async Task TemplateWithDuration(string name, int duration) => await TemplateAsync(name, duration);

    [Then(@"^""([^""]+)"" is listed first$")]
    public async Task ListedFirst(string name) =>
        await Expect(Rows(await driver.PageAsync()).First.Locator("td").First).ToHaveTextAsync(name);

    [When(@"^the user enters ""([^""]+)"" and duration (\d+) minutes and saves$")]
    public async Task EnterAndSave(string name, int minutes)
    {
        await driver.CreateResourceAsync(Laser);
        await driver.ActAsync();
        var page = await driver.GotoAsync("/events/templates/new");
        await SlotterDriver.FillAsync(NameField(page), name);
        var duration = page.GetByTestId("duration");
        await SlotterDriver.FillAsync(duration.GetByLabel(driver.Text("EventTemplate_Field_Duration"), new() { Exact = true }), minutes.ToString());
        var unit = duration.GetByRole(AriaRole.Combobox, new() { Name = driver.Text("Field_Unit"), Exact = true });
        await unit.ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = driver.Text("TimeUnit_Minutes"), Exact = true }).ClickAsync();
        await Expect(unit).ToHaveValueAsync(driver.Text("TimeUnit_Minutes"));
        await SaveAsync(page);
    }

    [Then(@"^the template list shows ""([^""]+)"" with duration (\d+) minutes$")]
    public async Task ListShows(string name, int minutes)
    {
        var page = await driver.GotoAsync("/events/templates");
        var row = Rows(page).Filter(new() { HasText = name });
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row).ToContainTextAsync(Duration(minutes));
    }

    [When(@"^the user chooses ""copy"", changes the name to ""([^""]+)"" and saves$")]
    public async Task CopyAndSave(string name)
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync("/events/templates");
        await Rows(page).First.GetByRole(AriaRole.Link, new() { Name = driver.Text("Common_Copy") }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("copy=\\d+"));
        await Expect(NameField(page)).Not.ToHaveValueAsync("");
        await SlotterDriver.FillAsync(NameField(page), name);
        await SaveAsync(page);
    }

    [Then(@"^both templates exist$")]
    public async Task BothExist()
    {
        var page = await driver.GotoAsync("/events/templates");
        await Expect(Rows(page)).ToHaveCountAsync(2);
    }

    [Given(@"^an event ""([^""]+)"" (\w+) (\d\d:\d\d)–(\d\d:\d\d) with the question ""([^""]+)""$")]
    public async Task EventWithQuestion(string name, string day, string start, string end, string question)
    {
        _question = question;
        _eventId = await driver.CreateEventAsync(new EventInput(name, null, WeekDay(day, start), WeekDay(day, end), null, null,
            await driver.AdminIdAsync(), [],
            new EventRegistrationInput(true, Questions: [new EventQuestionInput(question, BookingAttributeType.Checkbox, true)])));
    }

    [When(@"^the user chooses ""Save as template"" and saves$")]
    public async Task SaveAsTemplate()
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync($"/events/{_eventId}");
        await page.GetByTestId("save-as-template").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/events/templates/new\\?event=\\d+"));
        await Expect(NameField(page)).Not.ToHaveValueAsync("");
        await SaveAsync(page);
    }

    [Then(@"^a template ""([^""]+)"" with duration (\d+) minutes and the same question exists$")]
    public async Task TemplateWithQuestion(string name, int minutes)
    {
        var template = Assert.Single(await TemplatesAsync(), t => t.Name == name);
        Assert.Equal(minutes, template.DurationMinutes);
        Assert.Equal(_question, Assert.Single(template.Questions).Label);
    }

    [When(@"^the user chooses ""New event"", selects ""([^""]+)"" and sets the start to (\w+) (\d\d:\d\d)$")]
    public async Task NewEventFromTemplate(string name, string day, string time)
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync("/events");
        await page.GetByTestId("new-event").GetByRole(AriaRole.Button).ClickAsync();
        await page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/events/new\\?template=\\d+"));
        await Expect(NameField(page)).ToHaveValueAsync(name);
        await driver.SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", WeekDay(day, time));
    }

    [Then(@"^the form shows the end (\w+) (\d\d:\d\d)$")]
    public async Task FormShowsEnd(string day, string time)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByLabel(driver.Text("Blocked_EndDate"))).ToHaveValueAsync(WeekDay(day, time).ToString("d", driver.Culture));
        await Expect(page.GetByLabel(driver.Text("Blocked_EndTime"))).ToHaveValueAsync(time);
    }
}
