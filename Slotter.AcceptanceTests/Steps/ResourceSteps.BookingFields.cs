using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Booking fields in the resource form.</summary>
public sealed partial class ResourceSteps
{
    [When(@"^the user adds the required text field ""([^""]+)"" asked when booking to ""([^""]+)"" and saves$")]
    public async Task AddsField(string label, string name)
    {
        var page = await OpenEditAsync(name);
        await page.GetByTestId("add-booking-field").ClickAsync();
        var field = page.GetByTestId("booking-field").Last;
        await SlotterDriver.FillAsync(field.GetByLabel(driver.Text("Field_Label")), label);
        await Expect(field.Locator(".mud-select").Filter(new() { Has = page.GetByTestId("booking-field-type") }).First)
            .ToContainTextAsync(driver.Text("Event_QuestionType_Text"));
        await Expect(field.Locator(".mud-select").Filter(new() { Has = page.GetByTestId("booking-field-phase") }).First)
            .ToContainTextAsync(driver.Text("Field_Phase_Booking"));
        await field.GetByLabel(driver.Text("Event_Question_Required")).CheckAsync();
        await SaveSuccessfullyAsync(page);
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
}
