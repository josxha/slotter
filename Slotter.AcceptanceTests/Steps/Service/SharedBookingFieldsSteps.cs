using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.EventLog;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// The central list of booking fields and its assignments to groups and resources. Fields are text fields asked when booking unless a step
/// names choices; each group gets the resource "&lt;group&gt; resource" on first use. Bookings are Monday 13:00–14:00.
/// </summary>
[Binding]
[Scope(Feature = "booking-fields")]
public sealed class SharedBookingFieldsSteps(SlotterDriver driver, BookingFieldData data, CatalogSteps catalog)
{
    private BookingResult? _booking;
    private ResourceResult? _result;

    /// <summary>Field <paramref name="name"/> with the label <paramref name="name"/>, created on first use.</summary>
    private Task<int> FieldAsync(string name, params string[] choices) => LabeledFieldAsync(name, name, choices);

    /// <summary>Field <paramref name="name"/> with <paramref name="label"/>, created on first use.</summary>
    private async Task<int> LabeledFieldAsync(string name, string label, params string[] choices)
    {
        if (data.Fields.TryGetValue(name, out var id))
        {
            return id;
        }

        var field = choices.Length == 0
            ? new BookingField { Name = name, Label = label, Type = BookingAttributeType.Text }
            : new BookingField { Name = name, Label = label, Type = BookingAttributeType.Select, Choices = [.. choices] };
        var actor = await catalog.ActorAsync();
        var result = await driver.WithAsync<BookingFieldService, ResourceResult>(s => s.SaveAsync(actor, field));
        catalog.ExpectSaved(result);
        return data.Fields[name] = result.Id!.Value;
    }

    /// <summary>Group <paramref name="group"/> with its resource, the field assigned.</summary>
    private async Task AssignToGroupAsync(string group, int field, bool required = false)
    {
        var id = await driver.GroupAsync(group);
        var actor = await catalog.ActorAsync();
        await driver.WithAsync<ResourceGroupService, ResourceResult>(async s =>
        {
            var stored = (await s.GetAsync(id))!;
            stored.FieldAssignments.Add(new BookingFieldAssignment { FieldId = field, Required = required });
            var result = await s.SaveAsync(actor, stored);
            catalog.ExpectSaved(result);
            return result;
        });
        await driver.CreateResourceAsync(GroupResource(group), configure: r => r.GroupId = id);
    }

    private static string GroupResource(string group) => $"{group} resource";

    private Task<List<BookingFieldSummary>> ListAsync() => driver.WithAsync<BookingFieldService, List<BookingFieldSummary>>(s => s.GetAllAsync());

    // --- Assignments ---

    [Given(@"^the field ""([^""]+)"" is assigned to the groups ""([^""]+)"" and ""([^""]+)""$")]
    [Given(@"^""([^""]+)"" is assigned to ""([^""]+)"" and ""([^""]+)""$")]
    public async Task AssignedToGroups(string label, string first, string second)
    {
        var field = await FieldAsync(label);
        await AssignToGroupAsync(first, field);
        await AssignToGroupAsync(second, field);
    }

    [Given(@"^""([^""]+)"" is assigned as required to ""([^""]+)"" and not required to ""([^""]+)""$")]
    public async Task RequiredInOne(string label, string required, string optional)
    {
        var field = await FieldAsync(label);
        await AssignToGroupAsync(required, field, required: true);
        await AssignToGroupAsync(optional, field);
    }

    [Given(@"^""([^""]+)"" is assigned to group ""([^""]+)"" and, as required, to ""([^""]+)"" in that group$")]
    public async Task GroupAndResource(string label, string group, string resource)
    {
        var field = await FieldAsync(label);
        await AssignToGroupAsync(group, field);
        var groupId = await driver.GroupAsync(group);
        await driver.CreateResourceAsync(resource, configure: r =>
        {
            r.GroupId = groupId;
            r.FieldAssignments = [new BookingFieldAssignment { FieldId = field, Required = true }];
        });
    }

    [Given(@"^""([^""]+)"" is assigned to group ""([^""]+)""$")]
    public async Task AssignedToGroup(string label, string group) => await AssignToGroupAsync(group, await FieldAsync(label));

    [Given(@"^""([^""]+)"" with the choices ""([^""]+)"" and ""([^""]+)"" is assigned to ""([^""]+)"" and ""([^""]+)""$")]
    public async Task SelectAssigned(string label, string first, string second, string group, string otherGroup)
    {
        var field = await FieldAsync(label, first, second);
        await AssignToGroupAsync(group, field);
        await AssignToGroupAsync(otherGroup, field);
    }

    [When(@"^a resource is saved with ""([^""]+)"" assigned twice$")]
    public async Task AssignedTwice(string label)
    {
        var field = await FieldAsync(label);
        var resource = await catalog.NewResourceAsync("Laser cutter");
        resource.FieldAssignments = [new BookingFieldAssignment { FieldId = field }, new BookingFieldAssignment { FieldId = field }];
        await catalog.SaveResourceAsync(resource);
    }

    [Then(@"^the save is rejected with the message that the field is used twice$")]
    public void RejectedTwice() => catalog.ExpectRejected(ResourceIssueCodes.FieldAssignedTwice);

    // --- Booking ---

    /// <summary>The step names the booking page, so it opens it in the browser for tomorrow 13:00–14:00, which shows the details step.</summary>
    [When(@"^""(\w+)"" selects a resource of ""([^""]+)"" on the booking page$")]
    public async Task SelectsOfGroup(string userName, string group)
    {
        await data.UserAsync(userName);
        await driver.SignInAsync(userName);
        await driver.GotoAsync($"/book?resource={driver.Resource(GroupResource(group))}&start={driver.Day(1, 13):yyyy-MM-ddTHH:mm}&end={driver.Day(1, 14):yyyy-MM-ddTHH:mm}");
    }

    [Then(@"^the field ""([^""]+)"" is shown$")]
    public async Task Shown(string label) =>
        await Expect((await driver.PageAsync()).GetByRole(AriaRole.Textbox, new() { Name = label, Exact = true })).ToBeVisibleAsync();

    [Then(@"^""([^""]+)"" is shown once and is required$")]
    public async Task ShownOnceRequired(string label)
    {
        // A required field's accessible name ends with the required marker.
        var input = (await driver.PageAsync()).GetByRole(AriaRole.Textbox, new() { Name = label });
        await Expect(input).ToHaveCountAsync(1);
        await Expect(input).ToHaveJSPropertyAsync("required", true);
    }

    [When(@"^""(\w+)"" books a resource of ""([^""]+)"" without ""([^""]+)""$")]
    public async Task BooksOfGroupWithout(string userName, string group, string label) =>
        _booking = await data.BookAsync(userName, GroupResource(group), driver.Day(0, 13), driver.Day(0, 14));

    [Then(@"^the booking is created$")]
    public void Created() => Assert.True(_booking!.Succeeded, string.Join(", ", _booking.Problems));

    // --- Changes and deletion ---

    [When(@"^the choice ""([^""]+)"" is added to ""([^""]+)""$")]
    public async Task ChoiceAdded(string choice, string label)
    {
        var actor = await catalog.ActorAsync();
        await driver.WithAsync<BookingFieldService, ResourceResult>(async s =>
        {
            var field = (await s.GetAsync(data.Fields[label]))!.Value.Field;
            field.Choices.Add(choice);
            var result = await s.SaveAsync(actor, field);
            catalog.ExpectSaved(result);
            return result;
        });
    }

    /// <summary>Books the resource of each group that has the field, with the choice as answer.</summary>
    [Then(@"^booking a resource of either group offers ""([^""]+)"" for ""([^""]+)""$")]
    public async Task EitherGroupOffers(string choice, string label)
    {
        var summary = (await driver.WithAsync<BookingFieldService, (BookingField, BookingFieldSummary)?>(s => s.GetAsync(data.Fields[label])))!.Value.Item2;
        Assert.Equal(2, summary.Groups.Count);
        var day = 0;
        foreach (var group in summary.Groups)
        {
            var result = await data.BookAsync("jdoe", GroupResource(group), driver.Day(day, 13), driver.Day(day, 14), data.Values((label, choice)));
            Assert.True(result.Succeeded, string.Join(", ", result.Problems));
            day++;
        }
    }

    [Given(@"^""([^""]+)"" is not assigned and a booking has ""([^""]+)"" = ""([^""]+)""$")]
    public async Task UnassignedWithAnswer(string label, string sameLabel, string value)
    {
        await data.AddFieldsAsync("Laser cutter", new BookingField { Name = label, Label = label, Type = BookingAttributeType.Text });
        var booked = await data.BookAsync("jdoe", "Laser cutter", driver.Day(0, 13), driver.Day(0, 14), data.Values((sameLabel, value)));
        Assert.True(booked.Succeeded, string.Join(", ", booked.Problems));
        var actor = await catalog.ActorAsync();
        var stored = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource("Laser cutter"))))!;
        stored.FieldAssignments.Clear();
        catalog.ExpectSaved(await driver.WithAsync<ResourceService, ResourceResult>(s => s.SaveAsync(actor, stored)));
    }

    [When(@"^the user deletes ""([^""]+)""$")]
    public async Task Deletes(string label)
    {
        var actor = await catalog.ActorAsync();
        _result = catalog.Result = await driver.WithAsync<BookingFieldService, ResourceResult>(s => s.DeleteAsync(actor, data.Fields[label]));
    }

    [Then(@"^the deletion is rejected with the message that ""([^""]+)"" uses it$")]
    public void InUse(string owner) => catalog.ExpectRejected(ResourceIssueCodes.FieldInUse, arg: owner);

    [Then(@"^""([^""]+)"" no longer exists$")]
    public async Task NoLongerExists(string label)
    {
        catalog.ExpectSaved(_result);
        Assert.DoesNotContain(await ListAsync(), f => f.Name == label);
    }

    // --- Pages ---

    [Then(@"^""([^""]+)"" is listed with ""([^""]+)"" and ""([^""]+)""$")]
    public async Task Listed(string label, string first, string second)
    {
        var row = ListSteps.Row(await driver.PageAsync(), label);
        await Expect(row).ToContainTextAsync(first);
        await Expect(row).ToContainTextAsync(second);
    }

    /// <summary>"Paid by" is a select field with two choices.</summary>
    [Given(@"^the field ""([^""]+)"" with the label ""([^""]+)""$")]
    public Task FieldWithLabel(string name, string label) => LabeledFieldAsync(name, label, "Internal team", "Invoice");

    /// <summary>The step copies on the list page, so it uses the browser.</summary>
    [When(@"^the user copies ""([^""]+)"" and saves$")]
    public async Task Copies(string name)
    {
        var id = await FieldAsync(name, "Internal team", "Invoice");
        await catalog.ActorAsync();
        await driver.SignInAsync(CatalogSteps.Assistant);
        var page = await driver.GotoAsync("/booking-fields");
        await ListSteps.Row(page, name).GetByRole(AriaRole.Link, new() { Name = driver.Text("Common_Copy"), Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($@"/booking-fields/new\?copy={id}$"));
        await Expect(page.GetByLabel(driver.Text("Field_Name"), new() { Exact = true })).ToHaveValueAsync(driver.Text("Common_CopyName", name));
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/booking-fields$"));
    }

    [Then(@"^the field ""([^""]+)"" exists with the label ""([^""]+)"" and the same type and choices$")]
    public async Task CopyExists(string name, string label)
    {
        var copy = (await ListAsync()).Single(f => f.Name == name);
        var (field, _) = (await driver.WithAsync<BookingFieldService, (BookingField, BookingFieldSummary)?>(s => s.GetAsync(copy.Id)))!.Value;
        Assert.Equal((label, BookingAttributeType.Select), (field.Label, field.Type));
        Assert.Equal(["Internal team", "Invoice"], field.Choices);
    }

    // --- Names ---

    [Given(@"^the field ""([^""]+)""$")]
    public Task Field(string name) => FieldAsync(name);

    [When(@"^an authorized user saves the field ""([^""]+)"" with the label ""([^""]+)""$")]
    public async Task SavesWithLabel(string name, string label)
    {
        var actor = await catalog.ActorAsync();
        _result = catalog.Result = await driver.WithAsync<BookingFieldService, ResourceResult>(s =>
            s.SaveAsync(actor, new BookingField { Name = name, Label = label, Type = BookingAttributeType.Text }));
    }

    [When(@"^an authorized user saves another field with the name ""([^""]+)""$")]
    public Task SavesAnother(string name) => SavesWithLabel(name, "Payment");

    [Then(@"^the field ""([^""]+)"" exists with the label ""([^""]+)""$")]
    public async Task ExistsWithLabel(string name, string label)
    {
        catalog.ExpectSaved(_result);
        Assert.Contains(await ListAsync(), f => f.Name == name && f.Label == label);
    }

    [Then(@"^the save is rejected with the message that the name is already used$")]
    public void NameUsed() => catalog.ExpectRejected(ResourceIssueCodes.FieldNameDuplicate);

    // --- Event log ---

    [When(@"^a user creates the field ""([^""]+)""$")]
    public Task Creates(string label) => FieldAsync(label);

    [Then(@"^the event log contains an entry naming the user and ""([^""]+)""$")]
    public Task Logged(string label) => catalog.ExpectLoggedAsync(EventTypes.Resources.FieldCreated, label);
}
