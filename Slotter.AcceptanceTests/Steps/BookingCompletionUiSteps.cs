using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Steps.Service;
using Slotter.AcceptanceTests.Support;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Completion dialog and feedback form on the booking details page. "desk" holds "Complete bookings".</summary>
[Binding]
[Scope(Feature = "booking-ui")]
public sealed class BookingCompletionUiSteps(SlotterDriver driver, BookingFieldData data)
{
    [Given(@"^""([^""]+)"" has the feedback field ""([^""]+)"" \((.+)\) and ""(\w+)"" had a booking that ended an hour ago$")]
    public async Task EndedAnHourAgo(string resource, string label, string spec, string userName)
    {
        await data.AddFieldsAsync(resource, BookingFieldData.Feedback(label, spec));
        var result = await data.BookAsync(userName, resource, driver.Day(0, 13), driver.Day(0, 14));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        driver.Server.SetLocal(driver.Day(0, 15));
    }

    [When(@"^""(\w+)"" completes it on the details page with ((?:""[^""]+""(?: and |, )?)+) checked$")]
    public async Task CompletesChecked(string userName, string items)
    {
        var dialog = await OpenDialogAsync(userName);
        foreach (Match item in Regex.Matches(items, "\"([^\"]+)\""))
        {
            await dialog.GetByLabel(item.Groups[1].Value, new() { Exact = true }).CheckAsync();
        }

        await (await driver.PageAsync()).GetByTestId("complete-confirm").ClickAsync();
        await Expect((await driver.PageAsync()).GetByTestId("completed-info")).ToBeVisibleAsync();
    }

    [Then(@"^the details page shows ""([^""]+)"" with ""([^""]+)"" and ""([^""]+)"" as missing$")]
    public async Task ShowsWithMissing(string label, string value, string missing)
    {
        var row = (await driver.PageAsync()).GetByTestId("feedback-value").Filter(new() { HasText = label });
        await Expect(row).ToContainTextAsync(value);
        await Expect(row).ToContainTextAsync(driver.Text("Booking_Missing", missing));
    }

    [When(@"^""(\w+)"" enters ""([^""]+)"" for ""([^""]+)"" on the details page and saves$")]
    public async Task EntersFeedback(string userName, string value, string label)
    {
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync($"/bookings/{data.BookingId}");
        var form = page.GetByTestId("feedback-form");
        await SlotterDriver.FillAsync(form.GetByLabel(label), value);
        await form.GetByTestId("feedback-save").ClickAsync();
        await Expect(page.GetByTestId("feedback-value").Filter(new() { HasText = label })).ToContainTextAsync($"{userName}: {value}");
    }

    [Then(@"^""(\w+)"" sees ""([^""]+)"" for ""([^""]+)"" in the ""Complete"" dialog$")]
    public async Task SeesInDialog(string userName, string answer, string label)
    {
        var dialog = await OpenDialogAsync(userName);
        await Expect(dialog).ToContainTextAsync($"{label}: {answer}");
    }

    private async Task<ILocator> OpenDialogAsync(string userName)
    {
        await data.UserAsync(userName);
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync($"/bookings/{data.BookingId}");
        await page.GetByTestId("complete").ClickAsync();
        var dialog = page.GetByTestId("complete-dialog");
        await Expect(dialog).ToBeVisibleAsync();
        return dialog;
    }
}
