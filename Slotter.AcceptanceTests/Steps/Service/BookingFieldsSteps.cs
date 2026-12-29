using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Resources;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Arranging and reading booking fields for the steps of "booking-fields" and "booking-completion". Users the steps name are created on
/// first use: "desk" holds "Complete bookings", "assistant" "Book for others" and "View bookings", others "Book resources". Resources are
/// open Monday–Friday 12:00–18:00; bookings the steps leave open are Monday 13:00–14:00.
/// </summary>
public sealed class BookingFieldData(SlotterDriver driver)
{
    /// <summary>Field label → id of the fields the steps created.</summary>
    public Dictionary<string, int> Fields { get; } = [];

    public int? BookingId { get; set; }

    /// <summary>The resource the last field step arranged.</summary>
    public string? Resource { get; private set; }

    public async Task UserAsync(string userName)
    {
        if (driver.HasUser(userName))
        {
            return;
        }

        string[] permissions = userName switch
        {
            "desk" => [Permissions.CompleteBookings],
            "assistant" => [Permissions.BookForOthers, Permissions.ViewBookings],
            _ => [Permissions.BookResources],
        };
        await driver.CreateUserAsync(userName, permissions, act: false);
    }

    /// <summary>A field as the specs write it: "Label" with "(text, both)", "(text, either)", "(checkbox, staff)" or "(checklist "A", "B"; staff)".</summary>
    public static BookingField Feedback(string label, string spec)
    {
        var match = Regex.Match(spec, @"^(\w+)(?: ([^;]+))?[;,] (\w+)$");
        if (!match.Success)
        {
            throw new ArgumentException($"Unknown field \"{spec}\".");
        }

        return new BookingField
        {
            Name = label, Label = label,
            Type = Enum.Parse<BookingAttributeType>(match.Groups[1].Value, ignoreCase: true),
            Choices = Regex.Matches(match.Groups[2].Value, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList(),
            Phase = BookingFieldPhase.Feedback,
            FilledBy = Enum.Parse<BookingFieldFilledBy>(match.Groups[3].Value, ignoreCase: true),
        };
    }

    /// <summary>Adds <paramref name="fields"/> to <paramref name="resource"/>, creating it if needed; a camera is lent (end may lie outside opening hours).</summary>
    public async Task AddFieldsAsync(string resource, params BookingField[] fields)
    {
        Resource = resource;
        var id = await driver.CreateResourceAsync(resource, configure: r => r.EndRule = EndRule.EndMayExceed);
        var admin = await driver.AdministratorAsync();
        var stored = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(id)))!;
        stored.FieldAssignments.AddRange(fields.Select(BookingFieldAssignment.New));
        var result = await driver.WithAsync<ResourceService, ResourceResult>(s => s.SaveAsync(admin, stored));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        foreach (var assignment in (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(id)))!.FieldAssignments)
        {
            Fields[assignment.Field!.Label] = assignment.FieldId;
        }
    }

    public Dictionary<string, string?> Values(params (string Label, string? Value)[] values) =>
        values.ToDictionary(v => BookingFieldRules.KeyPrefix + Fields[v.Label], v => v.Value);

    /// <summary>Checklist value with <paramref name="items"/> checked.</summary>
    public static string Checked(params string[] items) => System.Text.Json.JsonSerializer.Serialize(items);

    /// <summary>Books <paramref name="resource"/> for <paramref name="userName"/>; a start in the past is arranged with the clock set back.</summary>
    public async Task<BookingResult> BookAsync(string userName, string resource, DateTime start, DateTime end,
        IReadOnlyDictionary<string, string?>? fields = null)
    {
        await UserAsync(userName);
        var request = new BookingRequest(driver.User(userName).Id, start, end, driver.Resource(resource), [], Fields: fields);
        BookingResult? result = null;
        var now = driver.Day(0, 9);
        await driver.Server.AtAsync(start < now ? start.AddDays(-1) : now, async () =>
            result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request)));
        if (result!.Succeeded)
        {
            BookingId = result.Id;
        }

        return result;
    }

    /// <summary>A booking of <paramref name="resource"/> for <paramref name="userName"/> last Friday 13:00–14:00.</summary>
    public async Task EndedAsync(string userName, string resource)
    {
        var result = await BookAsync(userName, resource, driver.Day(-3, 13), driver.Day(-3, 14));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    /// <summary>Completes the booking as the dialog does: with the current answers staff were shown.</summary>
    public async Task<BookingResult> CompleteAsync(string userName, IReadOnlyDictionary<string, string?>? values)
    {
        await UserAsync(userName);
        var details = await DetailsAsync();
        var shown = details.Completion.Inputs(details.Booking, BookingFieldGiver.Staff);
        return await driver.WithAsync<BookingService, BookingResult>(s => s.CompleteAsync(driver.Principal(userName), BookingId!.Value, values, shown));
    }

    public async Task FeedbackAsync(string userName, IReadOnlyDictionary<string, string?> values)
    {
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.GiveFeedbackAsync(driver.Principal(userName), BookingId!.Value, values));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    public async Task<BookingDetails> DetailsAsync() =>
        (await driver.WithAsync<BookingService, BookingDetails?>(async s => await s.GetAsync(await driver.AdministratorAsync(), BookingId!.Value)))!;

    /// <summary>The field rows of the booking in English as "Label: answer; answer".</summary>
    public async Task<List<string>> RowsAsync(BookingFieldPhase phase)
    {
        var details = await DetailsAsync();
        var localizer = driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>();
        return ServiceSteps.InEnglish(() => string.Join("\n", details.Completion.Rows(details.Booking, phase, localizer, "deleted user")
            .Select(r => $"{r.Label}: {string.Join("; ", r.Answers)}"))).Split('\n').ToList();
    }
}

/// <summary>Booking fields asked when booking through <see cref="BookingService"/>; bookings are for "Laser cutter" Monday 13:00–14:00.</summary>
[Binding]
[Scope(Feature = "booking-fields")]
public sealed class BookingFieldsSteps(SlotterDriver driver, BookingFieldData data)
{
    private BookingResult? _result;
    private IPage? _page;

    private static BookingField Field(string label, bool required = false) =>
        new() { Name = label, Label = label, Type = BookingAttributeType.Text, Required = required, Phase = BookingFieldPhase.Booking };

    [Given(@"^group ""([^""]+)"" has the field ""([^""]+)"" and ""([^""]+)"" in that group has the field ""([^""]+)""$")]
    public async Task GroupAndResourceFields(string group, string groupField, string resource, string resourceField)
    {
        var admin = await driver.AdministratorAsync();
        var newGroup = await driver.NewGroupAsync(group);
        newGroup.FieldAssignments = [BookingFieldAssignment.New(Field(groupField))];
        var saved = await driver.WithAsync<ResourceGroupService, ResourceResult>(s =>
            s.SaveAsync(admin, newGroup));
        Assert.True(saved.Succeeded);
        await driver.CreateResourceAsync(resource, configure: r =>
        {
            r.GroupId = saved.Id;
            r.FieldAssignments = [BookingFieldAssignment.New(Field(resourceField))];
        });
    }

    /// <summary>The step names the booking page, so it opens it in the browser for tomorrow 13:00–14:00, which shows the details step.</summary>
    [When(@"^""(\w+)"" selects ""([^""]+)"" on the booking page$")]
    public async Task Selects(string userName, string resource)
    {
        await data.UserAsync(userName);
        await driver.SignInAsync(userName);
        _page = await driver.GotoAsync($"/book?resource={driver.Resource(resource)}&start={driver.Day(1, 13):yyyy-MM-ddTHH:mm}&end={driver.Day(1, 14):yyyy-MM-ddTHH:mm}");
    }

    [Then(@"^the fields ""([^""]+)"" and ""([^""]+)"" are shown in this order$")]
    public async Task ShownInOrder(string first, string second)
    {
        foreach (var label in new[] { first, second })
        {
            await Expect(_page!.GetByRole(AriaRole.Textbox, new() { Name = label, Exact = true })).ToBeVisibleAsync();
        }

        // Retries until both labels are rendered; a snapshot of the labels can run before the second render.
        var pattern = new System.Text.RegularExpressions.Regex($"^\\s*({System.Text.RegularExpressions.Regex.Escape(first)}|{System.Text.RegularExpressions.Regex.Escape(second)})\\s*$");
        await Expect(_page!.Locator("label").Filter(new() { HasTextRegex = pattern })).ToHaveTextAsync([first, second]);
    }

    [Given(@"^""([^""]+)"" is lendable and has the hand-over field ""([^""]+)""$")]
    public async Task LendableWithHandOverField(string resource, string label)
    {
        await driver.CreateResourceAsync(resource, configure: r => (r.EndRule, r.Lendable) = (EndRule.EndMayExceed, true));
        await data.AddFieldsAsync(resource, new BookingField
        {
            Name = label, Label = label, Type = BookingAttributeType.Checkbox, Phase = BookingFieldPhase.HandOver, FilledBy = BookingFieldFilledBy.Staff,
        });
    }

    /// <summary>Waits for the devices of the loan, which the details step shows with the booking fields, then checks the field is missing.</summary>
    [Then(@"^the field ""([^""]+)"" is not shown$")]
    public async Task NotShown(string label)
    {
        await Expect(_page!.GetByLabel(driver.Text("Booking_Field_Devices")).First).ToBeVisibleAsync();
        await Expect(_page.GetByText(label, new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Given(@"^""([^""]+)"" has the field ""([^""]+)""$")]
    public Task HasField(string resource, string label) => data.AddFieldsAsync(resource, Field(label));

    [Given(@"^""([^""]+)"" has the required text field ""([^""]+)""$")]
    public Task HasRequiredField(string resource, string label) => data.AddFieldsAsync(resource, Field(label, required: true));

    [When(@"^""(\w+)"" books ""([^""]+)"" without ""([^""]+)""$")]
    public async Task BooksWithout(string userName, string resource, string label) =>
        _result = await data.BookAsync(userName, resource, driver.Day(0, 13), driver.Day(0, 14));

    [When(@"^""(\w+)"" books ""([^""]+)"" with ""([^""]+)"" = ""([^""]+)""$")]
    public async Task BooksWith(string userName, string resource, string label, string value) =>
        _result = await data.BookAsync(userName, resource, driver.Day(0, 13), driver.Day(0, 14), data.Values((label, value)));

    [Then(@"^the booking is rejected with a message at ""([^""]+)""$")]
    public void RejectedAt(string label)
    {
        Assert.False(_result!.Succeeded, "The booking was saved.");
        Assert.Contains(_result.Problems, p => p.Field == BookingFields.Attribute(BookingFieldRules.KeyPrefix + data.Fields[label]));
    }

    [Then(@"^the booking details (?:still )?show ""([^""]+)""$")]
    public async Task DetailsShow(string line) => Assert.Contains(line, await data.RowsAsync(BookingFieldPhase.Booking));

    [Given(@"^a booking of ""([^""]+)"" with ""([^""]+)"" = ""([^""]+)""$")]
    public async Task BookingWith(string userOrResource, string label, string value)
    {
        var (user, resource) = driver.HasUser(userOrResource) || userOrResource == "jdoe" ? (userOrResource, "Laser cutter") : ("jdoe", userOrResource);
        await data.AddFieldsAsync(resource, Field(label));
        var result = await data.BookAsync(user, resource, driver.Day(0, 13), driver.Day(0, 14), data.Values((label, value)));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    [When(@"^the field ""([^""]+)"" is removed from ""([^""]+)""$")]
    public async Task Removed(string label, string resource)
    {
        var admin = await driver.AdministratorAsync();
        var stored = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(resource))))!;
        stored.FieldAssignments.RemoveAll(a => a.Field!.Label == label);
        Assert.True((await driver.WithAsync<ResourceService, ResourceResult>(s => s.SaveAsync(admin, stored))).Succeeded);
    }

    [When(@"^""(\w+)"" changes ""([^""]+)"" to ""([^""]+)""$")]
    public async Task Changes(string userName, string label, string value)
    {
        await data.UserAsync(userName);
        var booking = (await data.DetailsAsync()).Booking;
        var request = new BookingRequest(booking.UserId!, booking.Start, booking.End, booking.ResourceId!.Value,
            booking.Values.Select(v => v.ValueId).OfType<int>().ToList(),
            Fields: data.Values((label, value)));
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(driver.Principal(userName), booking.Id, booking.ChangedAt, request));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    [Then(@"^the booking has a history entry with field ""([^""]+)"", old value ""([^""]+)"" and new value ""([^""]+)""$")]
    public async Task HistoryEntry(string label, string before, string after)
    {
        var entry = (await data.DetailsAsync()).History[0];
        Assert.Equal(BookingChangeKind.Changed, entry.Kind);
        var change = entry.Fields.Single(f => f.Field == BookingFields.Attributes);
        Assert.Contains($"{label}: {before}", change.Before);
        Assert.Contains($"{label}: {after}", change.After);
    }
}

/// <summary>
/// Feedback and completion through <see cref="BookingService"/>. Ended bookings the steps leave open are last Friday 13:00–14:00; "desk"
/// holds "Complete bookings".
/// </summary>
[Binding]
[Scope(Feature = "booking-completion")]
public sealed class BookingCompletionSteps(SlotterDriver driver, BookingFieldData data, ServiceSteps service)
{
    private BookingDetails? _details;
    private BookingResult? _result;

    // --- Arrange ---

    [When(@"^""(\w+)"" opens the details page of an ended booking of ""(\w+)""$")]
    public async Task OpensEnded(string userName, string owner)
    {
        await driver.CreateResourceAsync("Prusa MK4");
        await data.EndedAsync(owner, "Prusa MK4");
        _details = await driver.WithAsync<BookingService, BookingDetails?>(s => s.GetAsync(driver.Principal(userName), data.BookingId!.Value));
    }

    [Then(@"^""Complete"" is not offered$")]
    public void NotOffered() => Assert.False(_details?.Completion.CanComplete ?? false);

    [Given(@"^""([^""]+)"" has the feedback field ""([^""]+)"" \((.+)\)$")]
    public Task HasFeedbackField(string resource, string label, string spec) => data.AddFieldsAsync(resource, BookingFieldData.Feedback(label, spec));

    [Given(@"^""([^""]+)"" has the feedback field ""([^""]+)"" \((.+)\) and ""(\w+)"" entered ""([^""]+)""$")]
    public async Task FieldAndUserEntered(string resource, string label, string spec, string userName, string value)
    {
        await data.AddFieldsAsync(resource, BookingFieldData.Feedback(label, spec));
        await data.EndedAsync(userName, resource);
        await data.FeedbackAsync(userName, data.Values((label, value)));
    }

    [Given(@"^""([^""]+)"" has the feedback fields ""([^""]+)"" \(([^)]+)\) and ""([^""]+)"" \(([^)]+)\); ""(\w+)"" had ""\1"" until yesterday$")]
    public async Task FieldsAndLoan(string resource, string first, string firstSpec, string second, string secondSpec, string userName)
    {
        await data.AddFieldsAsync(resource, BookingFieldData.Feedback(first, firstSpec), BookingFieldData.Feedback(second, secondSpec));
        var result = await data.BookAsync(userName, resource, driver.Day(-3, 17), driver.Day(-1, 17));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    [Given(@"^""([^""]+)"" has the feedback field ""([^""]+)"" \((.+)\) and ""(\w+)"" has a lent loan of ""\1"" until Friday$")]
    public async Task FeedbackFieldAndLentLoan(string resource, string label, string spec, string userName)
    {
        await driver.CreateResourceAsync(resource, configure: r => (r.EndRule, r.Lendable) = (EndRule.EndMayExceed, true));
        await data.AddFieldsAsync(resource, BookingFieldData.Feedback(label, spec));
        var result = await data.BookAsync(userName, resource, driver.Day(0, 13), driver.Day(4, 13));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        await data.UserAsync("desk");
        BookingResult? handOver = null;
        await driver.Server.AtAsync(driver.Day(0, 13), async () =>
            handOver = await driver.WithAsync<BookingService, BookingResult>(s => s.HandOverAsync(driver.Principal("desk"), data.BookingId!.Value, null)));
        Assert.True(handOver!.Succeeded, string.Join(", ", handOver.Problems));
    }

    [Given(@"^a booking of ""([^""]+)"" that ends tomorrow$")]
    public async Task EndsTomorrow(string resource)
    {
        await data.AddFieldsAsync(resource);
        var result = await data.BookAsync("jdoe", resource, driver.Day(0, 13), driver.Day(1, 13));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    [Given(@"^the event ""([^""]+)"" ended yesterday, responsible ""(\w+)"", using ""([^""]+)"" with the feedback field ""([^""]+)"" \((.+)\)$")]
    public async Task EventEnded(string name, string responsible, string resource, string label, string spec)
    {
        await data.UserAsync(responsible);
        // Yesterday was Sunday: the resource is open every day.
        var daily = new Slotter.OpeningHours.OpeningHoursSchedule { Name = "Daily" };
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            daily.WeeklyWindows.Add(new Slotter.OpeningHours.WeeklyTimeWindow { DayOfWeek = day, StartMinute = 8 * 60, EndMinute = 20 * 60 });
        }

        var schedule = await driver.CreateScheduleAsync(daily);
        await driver.CreateResourceAsync(resource, configure: r => r.DefaultScheduleId = schedule);
        await data.AddFieldsAsync(resource, BookingFieldData.Feedback(label, spec));
        var id = await driver.CreateEventAsync(new Slotter.Events.EventInput(name, null, driver.Day(-1, 13), driver.Day(-1, 14), null, null,
            driver.User(responsible).Id, [new Slotter.Events.EventResourceInput(driver.Resource(resource), Slotter.Events.EventResourceMode.Use, null)]));
        await using var db = await driver.DbAsync();
        data.BookingId = (await db.Bookings.SingleAsync(b => b.EventId == id)).Id;
    }

    [Given(@"^""([^""]+)"" has the feedback field ""([^""]+)"" \((.+)\) and ""(\w+)"" had a booking that ended an hour ago$")]
    public async Task EndedAnHourAgo(string resource, string label, string spec, string userName)
    {
        await data.AddFieldsAsync(resource, BookingFieldData.Feedback(label, spec));
        var result = await data.BookAsync(userName, resource, driver.Day(0, 13), driver.Day(0, 14));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        driver.Server.SetLocal(driver.Day(0, 15));
    }

    [Given(@"^""([^""]+)"" has the required feedback field ""([^""]+)"" \((.+)\) and ""(\w+)"" had a booking that ended an hour ago$")]
    public async Task RequiredEndedAnHourAgo(string resource, string label, string spec, string userName)
    {
        var field = BookingFieldData.Feedback(label, spec);
        field.Required = true;
        await data.AddFieldsAsync(resource, field);
        var result = await data.BookAsync(userName, resource, driver.Day(0, 13), driver.Day(0, 14));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        driver.Server.SetLocal(driver.Day(0, 15));
    }

    // --- Act ---

    [When(@"^""(\w+)"" saves the feedback without ""([^""]+)""$")]
    public async Task SavesWithout(string userName, string label) =>
        _result = await driver.WithAsync<BookingService, BookingResult>(s =>
            s.GiveFeedbackAsync(driver.Principal(userName), data.BookingId!.Value, data.Values((label, null))));

    [When(@"^""(\w+)"" completes the booking of ""(\w+)"" with ((?:""[^""]+""(?: and |, )?)+) checked$")]
    public async Task CompletesChecked(string userName, string owner, string items)
    {
        await data.EndedAsync(owner, data.Resource!);
        var checkedItems = Regex.Matches(items, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToArray();
        var field = data.Fields.Single().Key;
        _result = await data.CompleteAsync(userName, data.Values((field, BookingFieldData.Checked(checkedItems))));
    }

    [When(@"^""(\w+)"" completes the booking with ""([^""]+)"" = ""([^""]+)""$")]
    public async Task CompletesWith(string userName, string label, string value) =>
        _result = await data.CompleteAsync(userName, data.Values((label, value)));

    [When(@"^""(\w+)"" holds ""Complete bookings"" and completes the booking with ""([^""]+)"" checked and ""([^""]+)"" = ""([^""]+)""$")]
    public async Task HoldsAndCompletes(string userName, string checkbox, string label, string value)
    {
        await driver.CreateUserAsync(userName, [Permissions.CompleteBookings], act: false);
        _result = await data.CompleteAsync(userName, data.Values((checkbox, BookingAttributeRules.True), (label, value)));
    }

    [When(@"^""(\w+)"" tries to complete it$")]
    public async Task TriesToComplete(string userName) => _result = await data.CompleteAsync(userName, null);

    [When(@"^""(\w+)"" enters ""([^""]+)"" and ""(\w+)"" completes the booking with ""([^""]+)"" = ""([^""]+)""$")]
    public async Task EntersAndCompletes(string userName, string entered, string staff, string label, string value)
    {
        await data.FeedbackAsync(userName, data.Values((label, entered)));
        _result = await data.CompleteAsync(staff, data.Values((label, value)));
    }

    [When(@"^""(\w+)"" enters ""([^""]+)"" on the details page$")]
    public async Task Enters(string userName, string value)
    {
        var details = await driver.WithAsync<BookingService, BookingDetails?>(s => s.GetAsync(driver.Principal(userName), data.BookingId!.Value));
        Assert.True(details!.Completion.CanGiveFeedback);
        await data.FeedbackAsync(userName, data.Values((details.Completion.UserFields.Single().Label, value)));
    }

    /// <summary>The booking is of "Prusa MK4" with the feedback field "Condition" (text, staff), unless a step arranged one.</summary>
    [When(@"^""(\w+)"" completes the booking of ""(\w+)""$")]
    public async Task Completes(string userName, string owner)
    {
        if (data.BookingId is null)
        {
            await data.AddFieldsAsync("Prusa MK4", BookingFieldData.Feedback("Condition", "text, staff"));
            await data.EndedAsync(owner, "Prusa MK4");
        }

        _result = await data.CompleteAsync(userName, data.Values(("Condition", "Fine")));
    }

    // --- Assert ---

    private void Succeeded() => Assert.True(_result!.Succeeded, string.Join(", ", _result.Problems));

    [Then(@"^the feedback is saved$")]
    public void FeedbackSaved() => Succeeded();

    [Then(@"^the booking shows ""([^""]+)"" and ""([^""]+)"" as missing$")]
    public async Task ShowsWithMissing(string line, string missing)
    {
        Succeeded();
        Assert.Contains(line, await data.RowsAsync(BookingFieldPhase.Feedback));
        var details = await data.DetailsAsync();
        var label = line[..line.IndexOf(':')];
        var answer = details.Completion.Rows(details.Booking, BookingFieldPhase.Feedback, driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>(), "")
            .Single(r => r.Label == label).Answers.Single();
        Assert.Equal([missing], answer.Missing);
    }

    [Then(@"^the (?:event's )?booking shows ""([^""]+)"" with ""([^""]+)"" and ""([^""]+)""$")]
    public Task ShowsBoth(string label, string first, string second) => ShowsAnswer(label, $"{first}; {second}");

    /// <summary>The only answer of a field for either side, as "who: value".</summary>
    [Then(@"^the booking shows ""([^""]+)"" with ""([^""]+)""$")]
    public async Task ShowsAnswer(string label, string answer)
    {
        Succeeded();
        Assert.Contains($"{label}: {answer}", await data.RowsAsync(BookingFieldPhase.Feedback));
    }

    [Then(@"^the history shows ""([^""]+)"" by ""(\w+)"" and ""([^""]+)"" by ""(\w+)""$")]
    public async Task HistoryShowsBy(string first, string firstBy, string second, string secondBy)
    {
        var history = (await data.DetailsAsync()).History;
        foreach (var (line, by) in new[] { (first, firstBy), (second, secondBy) })
        {
            Assert.Contains(history, e => e.Actor?.UserName == by && e.Fields.Any(f => f.After.Contains(line)));
        }
    }

    [Then(@"^the booking shows ""completed"" with ""(\w+)"", ""([^""]+)"" and ""([^""]+)""$")]
    public async Task ShowsCompleted(string userName, string first, string second)
    {
        Succeeded();
        var details = await data.DetailsAsync();
        Assert.True(details.Booking.IsCompleted);
        Assert.Equal(userName, details.Completion.CompletedBy?.UserName);
        var rows = await data.RowsAsync(BookingFieldPhase.Feedback);
        Assert.Contains(first, rows, StringComparer.OrdinalIgnoreCase);
        Assert.Contains(second, rows, StringComparer.OrdinalIgnoreCase);
    }

    [Then(@"^the completion is rejected with ""([^""]+)""$")]
    public void Rejected(string message)
    {
        Assert.False(_result!.Succeeded, "The booking was completed.");
        service.AssertReported(_result.Problems, message);
    }

    [Then(@"^the details page shows ""([^""]+)""$")]
    public async Task DetailsShow(string line) => Assert.Contains(line, await data.RowsAsync(BookingFieldPhase.Feedback));

    [Then(@"^the booking has a history entry ""completed"" by ""(\w+)"" with the field values$")]
    public async Task HistoryCompleted(string userName)
    {
        Succeeded();
        var entry = (await data.DetailsAsync()).History[0];
        Assert.Equal((BookingChangeKind.Completed, userName), (entry.Kind, entry.Actor?.UserName));
        Assert.Equal(["Condition: Fine"], entry.Fields.Single().After);
        Assert.Contains(await service.EventEntriesAsync(), e => e.Type == Slotter.EventLog.EventTypes.Bookings.Completed
            && e.SubjectId == data.BookingId.ToString());
    }
}
