using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookables;
using Slotter.Bookings;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Booking fields in the resource and group forms.</summary>
public sealed partial class ResourceSteps
{
    private IPage? _groupForm;

    [Given(@"^the text field ""([^""]+)"" asked when booking exists$")]
    public async Task TextFieldExists(string label)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<BookingFieldService, ResourceResult>(s =>
            s.SaveAsync(admin, new BookingField { Name = label, Label = label, Type = BookingAttributeType.Text, Phase = BookingFieldPhase.Booking }));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
    }

    [When(@"^the user assigns the field ""([^""]+)"" as required to ""([^""]+)"" and saves$")]
    public async Task AssignsField(string label, string name)
    {
        var page = await OpenEditAsync(name);
        await page.GetByTestId("add-booking-field").ClickAsync();
        var row = page.GetByTestId("booking-field").Last;
        await row.GetByLabel(driver.Text("Field_Assigned"), new() { Exact = true }).ClickAsync();
        var option = $"{label} ({driver.Text("Event_QuestionType_Text")}, {driver.Text("Field_Phase_Booking")})";
        await page.GetByRole(AriaRole.Option, new() { Name = option, Exact = true }).ClickAsync();
        await row.GetByRole(AriaRole.Checkbox, new() { Name = driver.Text("Event_Question_Required") }).CheckAsync();
        await SaveSuccessfullyAsync(page);
    }

    private List<string> _sameLabel = [];

    [Given(@"^the fields ""([^""]+)"" and ""([^""]+)"" both with the label ""([^""]+)""$")]
    public async Task FieldsWithSameLabel(string first, string second, string label)
    {
        var admin = await driver.AdministratorAsync();
        foreach (var name in new[] { first, second })
        {
            var result = await driver.WithAsync<BookingFieldService, ResourceResult>(s =>
                s.SaveAsync(admin, new BookingField { Name = name, Label = label, Type = BookingAttributeType.Text, Phase = BookingFieldPhase.Booking }));
            Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        }

        _sameLabel = [first, second];
        _sameLabelText = label;
    }

    private string _sameLabelText = "";

    [When(@"^the user opens the field choice in the form of ""([^""]+)""$")]
    public async Task OpensFieldChoice(string name)
    {
        var page = await OpenEditAsync(name);
        await page.GetByTestId("add-booking-field").ClickAsync();
        await page.GetByTestId("booking-field").Last.GetByLabel(driver.Text("Field_Assigned"), new() { Exact = true }).ClickAsync();
    }

    [Then(@"^both fields are offered by their names$")]
    public async Task OfferedByNames()
    {
        var page = await driver.PageAsync();
        foreach (var name in _sameLabel)
        {
            var option = $"{name} – {_sameLabelText} ({driver.Text("Event_QuestionType_Text")}, {driver.Text("Field_Phase_Booking")})";
            await Expect(page.GetByRole(AriaRole.Option, new() { Name = option, Exact = true })).ToBeVisibleAsync();
        }
    }

    /// <summary>A member of the resource's access role opens the booking page for tomorrow 13:00–14:00, which shows the details step.</summary>
    [Then(@"^booking ""([^""]+)"" asks for ""([^""]+)""$")]
    public async Task BookingAsks(string name, string label)
    {
        await OwnerAsync();
        await driver.SignInAsync(Owner);
        var page = await driver.GotoAsync($"/book?resource={driver.Resource(name)}&start={Tomorrow(13):yyyy-MM-ddTHH:mm}&end={Tomorrow(14):yyyy-MM-ddTHH:mm}");
        var input = page.GetByRole(AriaRole.Textbox, new() { Name = label });
        await Expect(input).ToBeVisibleAsync();
        await Expect(input).ToHaveJSPropertyAsync("required", true);
    }

    [When(@"^the user adds the new select field ""([^""]+)"" with the choices ""([^""]+)"" and ""([^""]+)"" to group ""([^""]+)"" and saves$")]
    public async Task AddsNewSelectField(string label, string first, string second, string group)
    {
        var row = await AddNewFieldAsync(label, group);
        // The outer element of the select is wider than the select itself; its centre lies outside it.
        await row.GetByRole(AriaRole.Combobox, new() { Name = driver.Text("Event_Question_Type"), Exact = true }).ClickAsync();
        await _groupForm!.GetByRole(AriaRole.Option, new() { Name = driver.Text("Event_QuestionType_Select"), Exact = true }).ClickAsync();
        await SlotterDriver.FillAsync(row.GetByLabel(driver.Text("Event_Question_Choices"), new() { Exact = true }), $"{first}\n{second}");
        await _groupForm.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save"), Exact = true }).ClickAsync();
        await Expect(_groupForm).ToHaveURLAsync(new Regex("/resource-groups$"));
    }

    [When(@"^the user adds the new field ""([^""]+)"" to group ""([^""]+)""$")]
    public async Task AddsNewField(string label, string group) => await AddNewFieldAsync(label, group);

    [When(@"^the user leaves the group form without saving$")]
    public async Task LeaveGroupForm()
    {
        await _groupForm!.GetByRole(AriaRole.Link, new() { Name = driver.Text("Res_Form_Back"), Exact = true }).Last.ClickAsync();
        await Expect(_groupForm).ToHaveURLAsync(new Regex("/resource-groups$"));
    }

    [Then(@"^the field ""([^""]+)"" exists in the field list$")]
    public async Task FieldListed(string label)
    {
        var page = await driver.GotoAsync("/booking-fields");
        await Expect(ListSteps.Row(page, label)).ToHaveCountAsync(1);
    }

    [Then(@"^no field ""([^""]+)"" exists$")]
    public async Task NoField(string label)
    {
        var page = await driver.GotoAsync("/booking-fields");
        await Expect(page.GetByText(driver.Text("Field_List_Empty")).Or(page.Locator("table"))).ToBeVisibleAsync();
        await Expect(ListSteps.Row(page, label)).ToHaveCountAsync(0);
    }

    [Then(@"^""([^""]+)"" has ""([^""]+)"" assigned$")]
    public async Task GroupHasField(string group, string label)
    {
        var page = await OpenGroupAsync(group);
        var name = $"{label} ({driver.Text("Event_QuestionType_Select")}, {driver.Text("Field_Phase_Booking")})";
        await Expect(page.GetByTestId("booking-field").GetByLabel(driver.Text("Field_Assigned"), new() { Exact = true })).ToHaveValueAsync(name);
    }

    /// <summary>Opens the group form and adds a new field with <paramref name="label"/>; returns its row.</summary>
    private async Task<ILocator> AddNewFieldAsync(string label, string group)
    {
        _groupForm = await OpenGroupAsync(group);
        await _groupForm.GetByTestId("new-booking-field-add").ClickAsync();
        var row = _groupForm.GetByTestId("booking-field").Last;
        await SlotterDriver.FillAsync(row.GetByLabel(driver.Text("Field_Name"), new() { Exact = true }), label);
        await SlotterDriver.FillAsync(row.GetByLabel(driver.Text("Field_Label"), new() { Exact = true }), label);
        return row;
    }

    private async Task<IPage> OpenGroupAsync(string group)
    {
        var id = await driver.GroupAsync(group);
        await driver.ActAsync();
        var page = await driver.GotoAsync($"/resource-groups/{id}");
        // The form renders the group after loading it; input before that is overwritten.
        await Expect(page.GetByLabel(driver.Text("Res_Form_Name"))).ToHaveValueAsync(group);
        return page;
    }
}
