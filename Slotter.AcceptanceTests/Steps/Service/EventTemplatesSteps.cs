using Slotter.Time;
using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Events;
using Slotter.OpeningHours;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Event templates through <see cref="EventTemplateService"/>; events from a template through <see cref="EventTemplateSummary.NewEvent"/>
/// and <see cref="EventService"/>, as the event form does. Templates a step arranges are saved by the administrator. "an authorized user"
/// and "admin" hold "Manage events" and "Manage event templates"; "assistant" holds "Manage events" and "Book resources". Resources are
/// open Monday–Friday 07:00–21:00. "Monday" is today.
/// </summary>
[Binding]
[Scope(Feature = "event-templates")]
public sealed class EventTemplatesSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Laser = "Laser cutter";
    private int? _template;
    private int? _event;
    private EventResult? _result;
    private EventSummary? _eventBefore;

    // --- Helpers ---

    private async Task<string> UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            string[] permissions = userName switch
            {
                "admin" or "authorized" => [Permissions.ManageEvents, Permissions.ManageEventTemplates, Permissions.BookResources],
                "assistant" => [Permissions.ManageEvents, Permissions.BookResources],
                _ => [Permissions.BookResources],
            };
            await driver.CreateUserAsync(userName, permissions, act: false);
        }

        return driver.User(userName).Id;
    }

    private async Task<int> ResourceAsync(string name, IReadOnlyCollection<string>? accessFor = null)
    {
        int schedule;
        try
        {
            schedule = driver.Schedule("Long day");
        }
        catch (InvalidOperationException)
        {
            var hours = new OpeningHoursSchedule { Name = "Long day" };
            for (var day = DayOfWeek.Monday; day <= DayOfWeek.Friday; day++)
            {
                hours.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 7 * 60, EndMinute = 21 * 60 });
            }

            schedule = await driver.CreateScheduleAsync(hours);
        }

        return await driver.CreateResourceAsync(name, accessFor, configure: r => r.DefaultScheduleId = schedule);
    }

    private static EventTemplateInput Input(string name = "Laser cutter introduction", int duration = 90, int? places = null,
        IReadOnlyList<EventResourceInput>? resources = null, EventRegistrationInput? registration = null) =>
        new(name, null, duration, places, null, resources ?? [], registration);

    private async Task<EventResult> SaveTemplateAsync(string? actor, int? id, EventTemplateInput input)
    {
        if (actor is not null)
        {
            await UserAsync(actor);
        }

        var principal = actor is null ? await driver.AdministratorAsync() : driver.Principal(actor);

        _result = await driver.WithAsync<EventTemplateService, EventResult>(s => s.SaveAsync(principal, id, input));
        if (_result.Succeeded)
        {
            _template = _result.Id;
        }

        return _result;
    }

    /// <summary>Saves a template as the administrator.</summary>
    private async Task<int> ArrangeAsync(EventTemplateInput input)
    {
        var result = await SaveTemplateAsync(null, null, input);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    private async Task<EventTemplateSummary?> TemplateAsync(int id)
    {
        var admin = await driver.AdministratorAsync();
        return await driver.WithAsync<EventTemplateService, EventTemplateSummary?>(s => s.GetAsync(admin, id));
    }

    private async Task<EventSummary> EventAsync(int id)
    {
        var admin = await driver.AdministratorAsync();
        return (await driver.WithAsync<EventService, EventSummary?>(s => s.GetAsync(admin, id)))!;
    }

    /// <summary>Creates an event from the template as <paramref name="actor"/>, starting at <paramref name="start"/> (default Thursday 09:45).</summary>
    private async Task<EventResult> CreateEventAsync(string actor, DateTime? start = null, Func<EventInput, EventInput>? change = null)
    {
        var actorId = await UserAsync(actor);
        var input = (await TemplateAsync(_template!.Value))!.NewEvent(start ?? service.At("09:45", ServiceSteps.Offset("Thursday")), actorId);
        input = change?.Invoke(input) ?? input;
        _result = await driver.WithAsync<EventService, EventResult>(s => s.SaveAsync(driver.Principal(actor), null, null, input, null));
        if (_result.Succeeded)
        {
            _event = _result.Id;
        }

        return _result;
    }

    private string Actor => driver.Actor ?? AccountSteps.DefaultUser;

    private void ExpectSaved() => Assert.True(_result!.Succeeded, string.Join(", ", _result.Problems.Select(p => p.Code)));

    // --- Permission ---

    [When(@"^the user creates an event from the template ""([^""]+)""$")]
    public async Task UserCreatesFromTemplate(string name)
    {
        await ArrangeAsync(Input(name));
        await CreateEventAsync(Actor);
    }

    [Then(@"^the event is saved$")]
    public void EventSaved() => ExpectSaved();

    // --- Data ---

    [When(@"^an authorized user saves the template ""([^""]+)"" with duration (\d+) minutes, (\d+) places, using ""([^""]+)"", registration for all signed-in users and the required checkbox question ""([^""]+)""$")]
    public async Task SaveIntroduction(string name, int duration, int places, string resource, string question)
    {
        var id = await ResourceAsync(resource);
        await SaveTemplateAsync("authorized", null, Input(name, duration, places, [new EventResourceInput(id, EventResourceMode.Use, null)],
            new EventRegistrationInput(true, EventRegistrationAccess.AllUsers, Questions: [new EventQuestionInput(question, BookingAttributeType.Checkbox, true)])));
    }

    [Then(@"^the template exists with these values$")]
    public async Task TemplateExists()
    {
        ExpectSaved();
        var template = (await TemplateAsync(_template!.Value))!;
        Assert.Equal(("Laser cutter introduction", 90, (int?)5), (template.Name, template.DurationMinutes, template.Places));
        Assert.Equal((driver.Resource(Laser), EventResourceMode.Use), (Assert.Single(template.Resources).ResourceId, template.Resources[0].Mode));
        Assert.Equal((true, EventRegistrationAccess.AllUsers), (template.RegistrationEnabled, template.RegistrationAccess));
        var question = Assert.Single(template.Questions);
        Assert.Equal(("I passed the online quiz", BookingAttributeType.Checkbox, true), (question.Label, question.Type, question.Required));
    }

    [When(@"^an authorized user saves the template ""([^""]+)"" with registration on, (\d+) places, minimum (\d+) and deadline (\d+) days$")]
    public async Task SaveWithMinimum(string name, int places, int minimum, int days) =>
        await SaveTemplateAsync("authorized", null, Input(name, places: places,
            registration: new EventRegistrationInput(true, MinimumParticipants: minimum, MinimumLead: new EventLead(days, TimeUnit.Days))));

    [Then(@"^the template exists with minimum (\d+) and deadline (\d+) days$")]
    public async Task TemplateWithMinimum(int minimum, int days)
    {
        ExpectSaved();
        var template = (await TemplateAsync(_template!.Value))!;
        Assert.Equal((minimum, new EventLead(days, TimeUnit.Days)), (template.MinimumParticipants, template.MinimumLead));
    }

    [When(@"^a template is saved with duration (\d+) minutes$")]
    public async Task SavedWithDuration(int duration) => await SaveTemplateAsync("authorized", null, Input(duration: duration));

    [Then(@"^the save is rejected with a message at the (duration|completion roles)$")]
    public void RejectedAt(string field)
    {
        Assert.False(_result!.Succeeded, "Saved.");
        if (field == "duration")
        {
            Assert.Contains(_result.Problems, p => p.Code == EventProblemCode.DurationOutOfRange && p.Field == EventFields.Duration);
        }
        else
        {
            Assert.Contains(_result.Problems, p => p.Code is EventProblemCode.CompletionRoleNotHeld or EventProblemCode.CompletionRoleNotHeldByResponsible
                && p.Field == EventFields.CompletionRole);
        }
    }

    // --- Checks ---

    [Given(@"^""(\w+)"" holds ""Manage event templates"" but not the role ""([^""]+)""$")]
    public async Task HoldsTemplatesNotRole(string userName, string role)
    {
        await driver.CreateUserAsync(userName, [Permissions.ManageEventTemplates, Permissions.ManageEvents], act: false);
        await driver.CreateRoleAsync(role, [], SlotterDriver.AdminName);
    }

    [When(@"^""(\w+)"" saves a template with completion role ""([^""]+)""$")]
    public async Task SavesWithCompletionRole(string userName, string role) =>
        await SaveTemplateAsync(userName, null, Input(registration: new EventRegistrationInput(true, CompletionRoleIds: [driver.RoleId(role)])));

    // --- Create an event from a template ---

    [Given(@"^the template ""([^""]+)"" with duration (\d+) minutes using ""([^""]+)""$")]
    public async Task TemplateUsing(string name, int duration, string resource) =>
        await ArrangeAsync(Input(name, duration, resources: [new EventResourceInput(await ResourceAsync(resource), EventResourceMode.Use, null)]));

    [When(@"^""(\w+)"" creates an event from it starting (\w+) (\d\d:\d\d)$")]
    public async Task CreatesStarting(string userName, string day, string time) =>
        await CreateEventAsync(userName, service.At(time, ServiceSteps.Offset(day)));

    [Then(@"^a scheduled event ""([^""]+)"" (\w+) (\d\d:\d\d)–(\d\d:\d\d) using ""([^""]+)"" with responsible ""(\w+)"" exists$")]
    public async Task ScheduledEventExists(string name, string day, string start, string end, string resource, string responsible)
    {
        ExpectSaved();
        var ev = await EventAsync(_event!.Value);
        var offset = ServiceSteps.Offset(day);
        Assert.Equal((name, service.At(start, offset), service.At(end, offset), EventStatus.Scheduled), (ev.Name, ev.Start, ev.End, ev.Status));
        Assert.Equal(driver.Resource(resource), Assert.Single(ev.Resources).ResourceId);
        Assert.Equal(driver.User(responsible).Id, ev.Responsible?.Id);
    }

    [Given(@"^the template ""([^""]+)"" with (\d+) places$")]
    public async Task TemplateWithPlaces(string name, int places) => await ArrangeAsync(Input(name, places: places));

    [When(@"^a user who holds only ""Manage events"" creates an event from it starting (\w+) (\d\d:\d\d) with (\d+) places$")]
    public async Task OrganizerCreatesWithPlaces(string day, string time, int places)
    {
        await driver.CreateUserAsync("organizer", [Permissions.ManageEvents], act: false);
        await CreateEventAsync("organizer", service.At(time, ServiceSteps.Offset(day)), input => input with { Places = places });
    }

    [Then(@"^the event is saved with (\d+) places$")]
    public async Task SavedWithPlaces(int places)
    {
        ExpectSaved();
        Assert.Equal(places, (await EventAsync(_event!.Value)).Places);
    }

    [Given(@"^the template ""([^""]+)"" with completion role ""([^""]+)"" and ""(\w+)"" does not hold ""\2""$")]
    public async Task TemplateWithCompletionRole(string name, string role, string userName)
    {
        await UserAsync(userName);
        var roleId = await driver.CreateRoleAsync(role, [], SlotterDriver.AdminName);
        await ArrangeAsync(Input(name, registration: new EventRegistrationInput(true, CompletionRoleIds: [roleId])));
    }

    [Given(@"^the template ""([^""]+)"" using ""([^""]+)"" and ""(\w+)"" may not book ""\2""$")]
    public async Task TemplateResponsibleWithoutAccess(string name, string resource, string userName)
    {
        await UserAsync(userName);
        // Only members of the role "Laser cutter access", which has none, may book the resource.
        var id = await ResourceAsync(resource, accessFor: []);
        await ArrangeAsync(Input(name, resources: [new EventResourceInput(id, EventResourceMode.Use, null)]));
    }

    [When(@"^an authorized user creates an event from it with responsible ""(\w+)""$")]
    public async Task CreatesWithResponsible(string userName)
    {
        var responsible = await UserAsync(userName);
        await CreateEventAsync("authorized", change: input => input with { ResponsibleUserId = responsible });
    }

    [Then(@"^the save is rejected naming ""([^""]+)""$")]
    public void RejectedNaming(string resource)
    {
        Assert.False(_result!.Succeeded, "The event was saved.");
        Assert.Contains(_result.Problems, p => p.Code == EventProblemCode.Resource && p.Resource == resource
            && p.Detail?.Issue?.Violation == BookingViolation.NoAccess);
    }

    [Given(@"^an event created from the template ""([^""]+)""$")]
    public Task EventFromTemplate(string name) => EventFromTemplateAsync(name, null);

    [Given(@"^an event created from the template ""([^""]+)"" with (\d+) places$")]
    public Task EventFromTemplateWithPlaces(string name, int places) => EventFromTemplateAsync(name, places);

    private async Task EventFromTemplateAsync(string name, int? places)
    {
        await ArrangeAsync(Input(name, places: places));
        await CreateEventAsync("assistant");
        ExpectSaved();
        _eventBefore = await EventAsync(_event!.Value);
    }

    [When(@"^an authorized user changes the template to (\d+) places$")]
    public async Task ChangeTemplatePlaces(int places)
    {
        var current = (await TemplateAsync(_template!.Value))!;
        await SaveTemplateAsync("authorized", current.Id, Input(current.Name, current.DurationMinutes, places));
        ExpectSaved();
    }

    [Then(@"^the event still has (\d+) places$")]
    public async Task EventStillHas(int places) => Assert.Equal(places, (await EventAsync(_event!.Value)).Places);

    // --- Deletions ---

    [Given(@"^the template ""([^""]+)"" has completion role ""([^""]+)""$")]
    public async Task TemplateHasCompletionRole(string name, string role)
    {
        var roleId = await driver.CreateRoleAsync(role, [], SlotterDriver.AdminName);
        await ArrangeAsync(Input(name, registration: new EventRegistrationInput(true, CompletionRoleIds: [roleId])));
    }

    [When(@"^the role ""([^""]+)"" is deleted$")]
    public async Task RoleDeleted(string role)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<RoleService, RoleResult>(s => s.DeleteAsync(admin, driver.RoleId(role)));
        Assert.True(result.Succeeded);
    }

    [Then(@"^the template remains without completion role$")]
    public async Task WithoutCompletionRole() => Assert.Empty((await TemplateAsync(_template!.Value))!.CompletionRoleIds);

    [When(@"^an authorized user deletes the template and confirms$")]
    public async Task DeleteTemplate() => await DeleteAsync("authorized");

    [When(@"^""(\w+)"" deletes the template ""([^""]+)""$")]
    public async Task UserDeletes(string userName, string name)
    {
        await ArrangeAsync(Input(name));
        await DeleteAsync(userName);
    }

    private async Task DeleteAsync(string userName)
    {
        await UserAsync(userName);
        _result = await driver.WithAsync<EventTemplateService, EventResult>(s => s.DeleteAsync(driver.Principal(userName), _template!.Value));
        ExpectSaved();
    }

    [Then(@"^the template no longer exists and the event is unchanged$")]
    public async Task TemplateGoneEventUnchanged()
    {
        Assert.Null(await TemplateAsync(_template!.Value));
        var ev = await EventAsync(_event!.Value);
        Assert.Equal((_eventBefore!.Name, _eventBefore.Start, _eventBefore.End, _eventBefore.ChangedAt), (ev.Name, ev.Start, ev.End, ev.ChangedAt));
    }

    [Then(@"^the event log contains ""event template deleted"" naming ""(\w+)"" and ""([^""]+)""$")]
    public async Task LogDeletion(string actor, string name) =>
        Assert.Contains(await service.EventLogAsync(), e => e.Contains("template", StringComparison.OrdinalIgnoreCase)
            && e.Contains("deleted", StringComparison.OrdinalIgnoreCase) && e.Contains(actor) && e.Contains(name));
}
