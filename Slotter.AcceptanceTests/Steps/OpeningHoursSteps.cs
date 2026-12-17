using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.OpeningHours;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Opening hours pages. Scenarios that arrange no schedule edit "Lab", open Monday–Friday 12:00–18:00. Times are "HH:mm–HH:mm".
/// </summary>
[Binding]
[Scope(Feature = "opening-hours-management-ui")]
public sealed class OpeningHoursSteps(SlotterDriver driver, ListSteps list)
{
    private const string Lab = "Lab";

    private DateOnly? _validFrom;
    private string? _exceptionReason;
    private DateOnly? _exceptionDate;

    [Given(@"^the schedules ""([^""]+)"" \(parent ""([^""]+)"", valid from (\d{4}-\d{2}-\d{2})\) and ""([^""]+)""$")]
    public async Task SchedulesWithParent(string child, string parent, string validFrom, string other)
    {
        await driver.CreateScheduleAsync(new OpeningHoursSchedule { Name = other, WeeklyWindows = Weekly("Monday–Friday", "07:00–20:00") });
        _validFrom = DateOnly.Parse(validFrom);
        await driver.CreateScheduleAsync(new OpeningHoursSchedule
        {
            Name = child, ValidFrom = _validFrom, WeeklyWindows = Weekly("Monday–Friday", "12:00–18:00"),
        }, parent);
    }

    /// <summary>"Building" Monday–Friday 07:00–18:00, "Lab" Monday–Friday 12:30–18:30 with a closed exception "Holiday" on today's Monday.</summary>
    [Given(@"^""Lab"" with parent ""Building"" as in the parent scenarios and a holiday on Monday of the previewed week$")]
    public async Task LabWithParentAndHoliday()
    {
        await driver.CreateScheduleAsync(new OpeningHoursSchedule { Name = "Building", WeeklyWindows = Weekly("Monday–Friday", "07:00–18:00") });
        var monday = DateOnly.FromDateTime(driver.Server.Today);
        await driver.CreateScheduleAsync(new OpeningHoursSchedule
        {
            Name = Lab,
            WeeklyWindows = Weekly("Monday–Friday", "12:30–18:30"),
            Exceptions = [new OpeningHoursException { StartDate = monday, EndDate = monday, Reason = "Holiday", IsClosed = true }],
        }, "Building");
    }

    [Given(@"^a schedule ""([^""]+)"" open (\w+) (\S+) with an exception on (\d{4}-\d{2}-\d{2})$")]
    public async Task ScheduleWithException(string name, string day, string window, string date)
    {
        var on = DateOnly.Parse(date);
        await driver.CreateScheduleAsync(new OpeningHoursSchedule
        {
            Name = name,
            WeeklyWindows = Weekly(day, window),
            Exceptions = [new OpeningHoursException { StartDate = on, EndDate = on, Reason = "Holiday", IsClosed = true }],
        });
        driver.Subject = name;
    }

    [Given(@"^""([^""]+)"" has colour (\w+)$")]
    public async Task HasColour(string name, string colour)
    {
        await driver.CreateScheduleAsync(new OpeningHoursSchedule
        {
            Name = name, Color = Enum.Parse<ScheduleColor>(colour, ignoreCase: true), WeeklyWindows = Weekly("Monday–Friday", "12:00–18:00"),
        });
        driver.Subject = name;
    }

    [When(@"^an authorized user creates ""([^""]+)"" with (\w+)–(\w+) (\S+) and (\w+) (\S+) and saves$")]
    public async Task Create(string name, string from, string to, string window, string otherDay, string otherWindow)
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync("/opening-hours/new");
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("OH_Form_Name")), name);
        await OpenDayAsync(page, Day(from));
        await SetWindowAsync(page, Day(from), 0, window);
        foreach (var day in Days(from, to).Skip(1))
        {
            await CopyAsync(page, Day(from), day);
        }

        await OpenDayAsync(page, Day(otherDay));
        await SetWindowAsync(page, Day(otherDay), 0, otherWindow);
        await SaveAsync(page);
        driver.Subject = name;
    }

    [When(@"^the user adds a window to (\w+) and enters (\S+) and (\S+)$")]
    public async Task AddWindow(string day, string first, string second)
    {
        var page = await OpenLabAsync();
        await SetWindowAsync(page, Day(day), 0, first);
        await DaySection(page, Day(day)).GetByRole(AriaRole.Button, new() { Name = driver.Text("OH_Form_AddWindow") }).ClickAsync();
        await SetWindowAsync(page, Day(day), 1, second);
        await SaveAsync(page);
    }

    [When(@"^the user switches (\w+) to closed and saves$")]
    public async Task SwitchClosed(string day)
    {
        var page = await OpenLabAsync();
        await page.GetByLabel(DayName(Day(day)), new() { Exact = true }).UncheckAsync();
        await SaveAsync(page);
    }

    /// <summary>Monday 12:00–14:00 and 13:00–15:00.</summary>
    [When(@"^the user enters overlapping windows and saves$")]
    public async Task Overlapping()
    {
        var page = await OpenLabAsync();
        await SetWindowAsync(page, DayOfWeek.Monday, 0, "12:00–14:00");
        await DaySection(page, DayOfWeek.Monday).GetByRole(AriaRole.Button, new() { Name = driver.Text("OH_Form_AddWindow") }).ClickAsync();
        await SetWindowAsync(page, DayOfWeek.Monday, 1, "13:00–15:00");
        await ClickSaveAsync(page);
        await Expect(DaySection(page, DayOfWeek.Monday).Locator(".mud-alert")).ToContainTextAsync(OverlapMessage);
    }

    /// <summary>Monday first gets 08:00–12:00, so the copies differ from what Tuesday–Thursday had.</summary>
    [When(@"^the user copies (\w+)'s windows to (\w+)–(\w+)$")]
    public async Task CopyWindows(string source, string from, string to)
    {
        var page = await OpenLabAsync();
        await SetWindowAsync(page, Day(source), 0, CopiedWindow);
        foreach (var day in Days(from, to))
        {
            await CopyAsync(page, Day(source), day);
        }
    }

    [When(@"^the user adds a closed exception ""([^""]+)"" on (\d{4}-\d{2}-\d{2}) and saves$")]
    public async Task AddException(string reason, string date)
    {
        (_exceptionReason, _exceptionDate) = (reason, DateOnly.Parse(date));
        var page = await OpenLabAsync();
        var dialog = await OpenExceptionDialogAsync(page);
        await SlotterDriver.FillAsync(dialog.GetByLabel(driver.Text("OH_Ex_Reason")), reason);
        var start = dialog.GetByLabel(driver.Text("OH_Ex_StartDate"));
        await start.FillAsync(DateOnly.Parse(date).ToString("d", driver.Culture));
        await start.PressAsync("Enter");
        await dialog.GetByLabel(driver.Text("OH_Ex_ClosedLabel")).CheckAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("OH_Ex_Apply"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
        await SaveAsync(page);
    }

    /// <summary>"Lab" has the closed exception on 1 May 2027.</summary>
    [When(@"^the user removes the exception ""([^""]+)"" and saves$")]
    public async Task RemoveException(string reason)
    {
        var date = new DateOnly(2027, 5, 1);
        _exceptionDate = date;
        await driver.CreateScheduleAsync(new OpeningHoursSchedule
        {
            Name = Lab,
            WeeklyWindows = Weekly("Monday–Friday", "12:00–18:00"),
            Exceptions = [new OpeningHoursException { StartDate = date, EndDate = date, Reason = reason, IsClosed = true }],
        });
        var page = await OpenLabAsync();
        await ExceptionRow(page, reason).GetByRole(AriaRole.Button, new() { Name = driver.Text("OH_Delete") }).ClickAsync();
        await SaveAsync(page);
    }

    [When(@"^the user leaves the reason empty in the exception dialog and applies$")]
    public async Task ExceptionWithoutReason()
    {
        var page = await OpenLabAsync();
        var dialog = await OpenExceptionDialogAsync(page);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("OH_Ex_Apply"), Exact = true }).ClickAsync();
    }

    [When(@"^the user opens the preview of that week$")]
    public Task OpenPreview() => OpenLabAsync();

    [When(@"^the user deletes ""([^""]+)"" and (confirms|cancels the dialog)$")]
    public async Task Delete(string name, string answer)
    {
        Assert.True(name == Lab, $"Only \"{Lab}\", the default schedule, is arranged here, not \"{name}\".");
        await driver.ScheduleAsync();
        await driver.ActAsync();
        var page = await driver.GotoAsync("/opening-hours");
        driver.Subject = name;
        await ListSteps.Row(page, name).GetByRole(AriaRole.Button, new() { Name = driver.Text("OH_Delete") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Expect(dialog).ToContainTextAsync(driver.Text("OH_Delete_Confirm", name));
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text(answer == "confirms" ? "OH_Delete" : "OH_Cancel"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [When(@"^the user chooses ""copy"", renames it to ""([^""]+)"", changes the validity and saves$")]
    public async Task CopyNextSemester(string name)
    {
        var page = await list.OpenCopyAsync(driver.Subject!);
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("OH_Form_Name")), name);
        var validFrom = page.GetByLabel(driver.Text("OH_Form_ValidFrom"));
        await validFrom.FillAsync(new DateOnly(2030, 4, 1).ToString("d", driver.Culture));
        await validFrom.PressAsync("Enter");
        await SaveAsync(page);
    }

    [When(@"^the user copies ""([^""]+)""$")]
    public Task CopySchedule(string name) => list.OpenCopyAsync(name);

    [Then(@"^the list of schedules is shown$")]
    public async Task ListShown()
    {
        await driver.ExpectNoAccessDeniedAsync();
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = driver.Text("OH_List_Title"), Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^""([^""]+)"" is listed before ""([^""]+)"" and ""([^""]+)"" shows parent ""([^""]+)"" and the validity start$")]
    public async Task ListedBefore(string first, string second, string child, string parent)
    {
        var page = await driver.PageAsync();
        await Expect(ListSteps.DataRows(page).Locator("td:first-child a")).ToHaveTextAsync([first, second]);
        await Expect(ListSteps.Row(page, child)).ToContainTextAsync(parent);
        await Expect(ListSteps.Row(page, child)).ToContainTextAsync(driver.Text("OH_Validity_From", _validFrom!.Value.ToString("d", driver.Culture)));
    }

    [Then(@"^the schedule is saved, a success message is shown and the list contains ""([^""]+)""$")]
    public async Task Saved(string name)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("OH_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/opening-hours$"));
        await Expect(ListSteps.Row(page, name)).ToContainTextAsync("Mon–Thu 12:30–18:30");
        await Expect(ListSteps.Row(page, name)).ToContainTextAsync("Fri 12:30–15:30");
    }

    [Then(@"^both windows are saved for (\w+)$")]
    public async Task BothSaved(string day)
    {
        var page = await ReopenAsync();
        await ExpectWindowsAsync(page, Day(day), "12:30–13:15", "13:45–18:30");
    }

    [Then(@"^(\w+) has no windows$")]
    public async Task NoWindows(string day)
    {
        var page = await ReopenAsync();
        await Expect(page.GetByLabel(DayName(Day(day)), new() { Exact = true })).Not.ToBeCheckedAsync();
        await ExpectWindowsAsync(page, Day(day));
        await Expect(DaySection(page, Day(day))).ToContainTextAsync(driver.Text("OH_Closed"));
    }

    [Then(@"^an error is shown at the affected weekday, nothing is saved and the entered values remain$")]
    public async Task OverlapError()
    {
        var page = await driver.PageAsync();
        await Expect(DaySection(page, DayOfWeek.Monday).Locator(".mud-alert")).ToHaveTextAsync(OverlapMessage);
        await Expect(DaySection(page, DayOfWeek.Tuesday).Locator(".mud-alert")).ToHaveCountAsync(0);
        await ExpectWindowsAsync(page, DayOfWeek.Monday, "12:00–14:00", "13:00–15:00");
        page = await ReopenAsync();
        await ExpectWindowsAsync(page, DayOfWeek.Monday, "12:00–18:00");
    }

    [Then(@"^(\w+)–(\w+) show the same windows as (\w+) \(saved with the form\)$")]
    public async Task SameWindows(string from, string to, string source)
    {
        var page = await driver.PageAsync();
        await ExpectWindowsAsync(page, Day(source), CopiedWindow);
        foreach (var day in Days(from, to))
        {
            await ExpectWindowsAsync(page, day, CopiedWindow);
        }

        await SaveAsync(page);
        page = await ReopenAsync();
        foreach (var day in Days(from, to))
        {
            await ExpectWindowsAsync(page, day, CopiedWindow);
        }
    }

    [Then(@"^the exception is listed and (\d{4}-\d{2}-\d{2}) is closed$")]
    public async Task ExceptionListed(string date)
    {
        var page = await ReopenAsync();
        Assert.Equal(DateOnly.Parse(date), _exceptionDate);
        var row = ExceptionRow(page, _exceptionReason!);
        await Expect(row).ToContainTextAsync(DateOnly.Parse(date).ToString("d", driver.Culture));
        await Expect(row).ToContainTextAsync(driver.Text("OH_Closed"));
    }

    [Then(@"^(\d{4}-\d{2}-\d{2}) follows the weekly windows again$")]
    public async Task NoException(string date)
    {
        Assert.Equal(DateOnly.Parse(date), _exceptionDate);
        var page = await ReopenAsync();
        await Expect(page.GetByText(driver.Text("OH_Form_NoExceptions"))).ToBeVisibleAsync();
        await Expect(page.GetByText(DateOnly.Parse(date).ToString("d", driver.Culture))).ToHaveCountAsync(0);
    }

    [Then(@"^the dialog stays open and the reason field shows ""([^""]+)""$")]
    public async Task ReasonRequired(string message)
    {
        var dialog = (await driver.PageAsync()).GetByRole(AriaRole.Dialog);
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog.GetByText(message, new() { Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^Monday shows ""closed"" with the holiday's reason and the other days show the intersected windows$")]
    public async Task PreviewShown()
    {
        var page = await driver.PageAsync();
        var preview = page.Locator("table").Filter(new() { HasText = driver.Text("OH_Preview_Note") });
        var rows = preview.Locator("tbody tr");
        await Expect(rows).ToHaveCountAsync(7);
        await Expect(rows.Nth(0)).ToContainTextAsync(new Regex($"{DayName(DayOfWeek.Monday)}.*{driver.Text("OH_Closed")}.*Holiday", RegexOptions.Singleline));
        for (var i = 1; i < 5; i++)
        {
            await Expect(rows.Nth(i).Locator("td").Nth(1)).ToHaveTextAsync("12:30–18:00");
        }
    }

    [Then(@"^""([^""]+)"" disappears from the list and a success message is shown$")]
    public async Task Disappears(string name)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("OH_Deleted", name))).ToBeVisibleAsync();
        await Expect(ListSteps.Row(page, name)).ToHaveCountAsync(0);
    }

    [Then(@"^a second schedule ""([^""]+)"" exists with the same hours and exception, and ""([^""]+)"" is unchanged$")]
    public async Task CopyExists(string copy, string original)
    {
        var page = await driver.GotoAsync("/opening-hours");
        await Expect(ListSteps.Row(page, copy)).ToContainTextAsync("Mon 09:00–18:00");
        await Expect(ListSteps.Row(page, copy)).ToContainTextAsync(driver.Text("OH_Validity_From", new DateOnly(2030, 4, 1).ToString("d", driver.Culture)));
        await Expect(ListSteps.Row(page, original)).ToContainTextAsync("Mon 09:00–18:00");
        await Expect(ListSteps.Row(page, original)).ToContainTextAsync(driver.Text("OH_Validity_Always"));
        foreach (var name in new[] { copy, original })
        {
            page = await driver.GotoAsync("/opening-hours");
            await ListSteps.Row(page, name).GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync();
            await Expect(page.GetByLabel(driver.Text("OH_Form_Name"))).ToHaveValueAsync(name);
            await Expect(ExceptionRow(page, "Holiday")).ToContainTextAsync(new DateOnly(2026, 12, 24).ToString("d", driver.Culture));
        }
    }

    [Then(@"^""([^""]+)"" is listed with colour (\w+)$")]
    public async Task ListedWithColour(string name, string colour) =>
        await Expect(ListSteps.Row(await driver.PageAsync(), name).Locator($".oh-{colour.ToLowerInvariant()}"))
            .ToHaveAttributeAsync("title", driver.Text($"OH_Color_{Capitalized(colour)}"));

    [Then(@"^the new form has colour (\w+)$")]
    public async Task FormColour(string colour) =>
        // MudSelect shows the chosen value as the text of its combobox; its input is hidden.
        await Expect((await driver.PageAsync()).GetByRole(AriaRole.Combobox, new() { Name = driver.Text("OH_Form_Color"), Exact = true }))
            .ToHaveTextAsync(driver.Text($"OH_Color_{Capitalized(colour)}"));

    private static string Capitalized(string word) => char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant();

    private static DayOfWeek Day(string name) => Enum.Parse<DayOfWeek>(name, ignoreCase: true);

    private static IEnumerable<DayOfWeek> Days(string from, string to)
    {
        for (var day = Day(from); ; day = (DayOfWeek)(((int)day + 1) % 7))
        {
            yield return day;
            if (day == Day(to))
            {
                yield break;
            }
        }
    }

    /// <summary>Windows of "Monday–Friday" or "Monday" from "HH:mm–HH:mm".</summary>
    private static List<WeeklyTimeWindow> Weekly(string days, string window)
    {
        var range = days.Split('–');
        var (start, end) = Minutes(window);
        return Days(range[0], range[^1]).Select(d => new WeeklyTimeWindow { DayOfWeek = d, StartMinute = start, EndMinute = end }).ToList();
    }

    private static (int Start, int End) Minutes(string window)
    {
        var parts = window.Split('–').Select(TimeOnly.Parse).ToArray();
        return (parts[0].Hour * 60 + parts[0].Minute, parts[1].Hour * 60 + parts[1].Minute);
    }

    private string DayName(DayOfWeek day) => driver.Culture.DateTimeFormat.GetDayName(day);

    private ILocator DaySection(IPage page, DayOfWeek day) =>
        page.Locator(".mud-grid").Filter(new() { Has = page.GetByLabel(DayName(day), new() { Exact = true }) }).Last;

    private ILocator ExceptionRow(IPage page, string reason) =>
        page.Locator("tr").Filter(new() { Has = page.GetByRole(AriaRole.Cell, new() { Name = reason, Exact = true }) });

    private async Task OpenDayAsync(IPage page, DayOfWeek day)
    {
        await page.GetByLabel(DayName(day), new() { Exact = true }).CheckAsync();
        await Expect(DaySection(page, day).GetByLabel(driver.Text("OH_Form_From"), new() { Exact = true })).ToHaveCountAsync(1);
    }

    private async Task SetWindowAsync(IPage page, DayOfWeek day, int index, string window)
    {
        var times = window.Split('–');
        var section = DaySection(page, day);
        foreach (var (label, time) in new[] { ("OH_Form_From", times[0]), ("OH_Form_To", times[1]) })
        {
            var input = section.GetByLabel(driver.Text(label), new() { Exact = true }).Nth(index);
            await input.FillAsync(time);
            await input.PressAsync("Tab");
            await Expect(input).ToHaveValueAsync(time);
        }
    }

    private const string CopiedWindow = "08:00–12:00";

    private string OverlapMessage => driver.Text("OH_Err_WindowsOverlap", DayName(DayOfWeek.Monday), "12:00–14:00", "13:00–15:00");

    /// <summary>Waits until the day's time inputs show exactly <paramref name="windows"/> ("HH:mm–HH:mm").</summary>
    private async Task ExpectWindowsAsync(IPage page, DayOfWeek day, params string[] windows)
    {
        var section = DaySection(page, day);
        foreach (var (label, part) in new[] { ("OH_Form_From", 0), ("OH_Form_To", 1) })
        {
            var inputs = section.GetByLabel(driver.Text(label), new() { Exact = true });
            await Expect(inputs).ToHaveCountAsync(windows.Length);
            for (var i = 0; i < windows.Length; i++)
            {
                await Expect(inputs.Nth(i)).ToHaveValueAsync(windows[i].Split('–')[part]);
            }
        }
    }

    private async Task CopyAsync(IPage page, DayOfWeek source, DayOfWeek target)
    {
        await DaySection(page, source).GetByRole(AriaRole.Button, new() { Name = driver.Text("OH_Form_CopyTo") }).ClickAsync();
        await page.GetByRole(AriaRole.Menuitem, new() { Name = DayName(target), Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(0);
    }

    private async Task<ILocator> OpenExceptionDialogAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("OH_Form_AddException") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Expect(dialog).ToBeVisibleAsync();
        return dialog;
    }

    private async Task<IPage> OpenLabAsync()
    {
        var id = await driver.ScheduleAsync();
        driver.Subject = Lab;
        await driver.ActAsync();
        return await driver.GotoAsync($"/opening-hours/{id}");
    }

    private async Task<IPage> ReopenAsync() => await driver.GotoAsync($"/opening-hours/{driver.Schedule(driver.Subject!)}");

    private async Task ClickSaveAsync(IPage page) =>
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("OH_Form_Save"), Exact = true }).ClickAsync();

    /// <summary>Saves and waits until the app saved and returned to the list.</summary>
    private async Task SaveAsync(IPage page)
    {
        await ClickSaveAsync(page);
        await Expect(page.GetByText(driver.Text("OH_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/opening-hours$"));
    }
}
