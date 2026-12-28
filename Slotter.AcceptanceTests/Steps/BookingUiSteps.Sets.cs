using Microsoft.Playwright;
using Reqnroll;
using Slotter.Authorization;
using Slotter.Bookings;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Sets and their members on the booking page.</summary>
public sealed partial class BookingUiSteps
{
    [Given(@"^the set ""([^""]+)"" with the member ""([^""]+)""$")]
    public async Task SetWithMember(string set, string member) => await driver.CreateSetAsync(set, [member]);

    [Given(@"^the set ""([^""]+)"" with the members ""([^""]+)"" and ""([^""]+)"" and a block of ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task SetWithBlockedMember(string set, string first, string second, string member, string start, string end, string reason)
    {
        await driver.CreateSetAsync(set, [first, second]);
        await driver.CreateBlockedTimeAsync([member], At(start), At(end), reason);
    }

    [When(@"^""(\w+)"" opens `/book`$")]
    public async Task OpensBook(string userName)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.SignInAsync(userName);
        await driver.GotoAsync("/book");
    }

    [Then(@"^""([^""]+)"" is offered and ""([^""]+)"" is not$")]
    public async Task OfferedNotOther(string offered, string other)
    {
        var page = await driver.PageAsync();
        await Expect(Chip(page, offered)).ToBeVisibleAsync();
        await Expect(Chip(page, other)).ToHaveCountAsync(0);
    }

    /// <summary>The app writes "{member} blocked {period}: {reason}"; a blocked member leaves the other instances free.</summary>
    [Then(@"^the page shows ""([^""]+) blocked Monday (\d\d:\d\d)–(\d\d:\d\d): ([^""]+)"" and Monday is selectable$")]
    public async Task MemberNoteShown(string member, string start, string end, string reason)
    {
        var page = await driver.PageAsync();
        var period = driver.InUiCulture(() => BookingFormat.Interval(At(start), At(end)));
        await Expect(page.GetByTestId("blocked-notes")).ToContainTextAsync(driver.Text("Book_Blocked", member, period, reason));
        await Expect(DayButton(page, At("00:00"))).ToBeEnabledAsync();
    }
}
