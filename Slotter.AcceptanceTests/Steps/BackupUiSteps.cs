using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Backups;
using Slotter.Components.Pages.Backups;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Backups page. The page is opened by a user with every permission unless a step names one; data is arranged through
/// <see cref="BackupData"/>. Today is Monday 2030-01-14 09:00.
/// </summary>
[Binding]
[Scope(Feature = "backup-management-ui")]
public sealed class BackupUiSteps(SlotterDriver driver, BackupData data)
{
    private const string User = "authorized";
    private string? _before;
    private string? _summary;

    private async Task<IPage> OpenAsync()
    {
        await driver.EnsureUserAsync(User, [.. Permissions.All]);
        await driver.SignInAsync(User);
        return await driver.GotoAsync("/backups");
    }

    private static ILocator Rows(IPage page) => page.GetByTestId("backup-list").Locator("tbody tr");

    private ILocator Button(ILocator scope, string key) => scope.GetByRole(AriaRole.Button, new() { Name = driver.Text(key), Exact = true });

    private static ILocator Dialog(IPage page) => page.GetByRole(AriaRole.Dialog);

    private string SectionName(BackupSection section) => driver.Text($"Backups_Section_{section}");

    private ILocator SectionBox(ILocator dialog, BackupSection section) => dialog.GetByRole(AriaRole.Checkbox, new() { Name = SectionName(section), Exact = true });

    [Given(@"^a user who holds every permission but not ""([^""]+)"" and not ""([^""]+)""$")]
    public Task AllBut(string first, string second)
    {
        var excluded = new[] { first, second }.Select(name => Permissions.All.Single(p => driver.Text($"Permission_{p}") == name)).ToList();
        return driver.CreateUserAsync(AccountSteps.DefaultUser, [.. Permissions.All.Except(excluded)]);
    }

    [Then(@"^the ""([^""]+)"" button is not shown$")]
    public async Task ButtonNotShown(string label)
    {
        var page = await driver.PageAsync();
        await driver.ExpectNoAccessDeniedAsync();
        await Expect(page.GetByTestId("schedule-summary")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = label, Exact = true })).ToHaveCountAsync(0);
    }

    // --- List ---

    [Given(@"^a scheduled backup and a one-time backup$")]
    public async Task ScheduledAndOneTime()
    {
        var admin = await driver.AdministratorAsync();
        await data.WithAsync(s => s.SaveScheduleAsync(admin, new BackupSchedule { Frequency = BackupFrequency.Daily }));
        driver.Server.SetLocal(driver.Day(1, 3));
        await driver.Server.Services.GetRequiredService<BackupScheduler>().RunDueAsync();
        driver.Server.SetLocal(driver.Day(1, 9));
        await data.CreateAsync([BackupSection.Roles]);
    }

    [Then(@"^both backups are listed with their kind, newest first$")]
    public async Task BothListed()
    {
        var rows = Rows(await driver.PageAsync());
        await Expect(rows).ToHaveCountAsync(2);
        await Expect(rows.Nth(0).GetByTestId("kind")).ToHaveTextAsync(driver.Text("Backups_Kind_OneTime"));
        await Expect(rows.Nth(1).GetByTestId("kind")).ToHaveTextAsync(driver.Text("Backups_Kind_Scheduled"));
    }

    // --- Create ---

    private async Task<ILocator> OpenCreateAsync()
    {
        var page = await OpenAsync();
        await Button(page.Locator("body"), "Backups_Create").ClickAsync();
        var dialog = Dialog(page);
        await Expect(dialog).ToBeVisibleAsync();
        return dialog;
    }

    [When(@"^the user checks only bookings in the create dialog$")]
    public async Task OnlyBookings()
    {
        var dialog = await OpenCreateAsync();
        // All but the event log are checked: uncheck them except bookings.
        foreach (var section in BackupCatalog.DefaultSections.Where(s => s != BackupSection.Bookings).Reverse())
        {
            var box = SectionBox(dialog, section);
            if (await box.IsEnabledAsync() && await box.IsCheckedAsync())
            {
                // Unchecking a section that another selected section needs keeps it checked (and marked), so only click.
                await box.ClickAsync();
            }
        }
    }

    [Then(@"^users, resources and roles are checked and marked ""required by Bookings""$")]
    public async Task RequiredByBookings()
    {
        var dialog = Dialog(await driver.PageAsync());
        foreach (var section in new[] { BackupSection.Users, BackupSection.Resources, BackupSection.Roles })
        {
            await Expect(SectionBox(dialog, section)).ToBeCheckedAsync();
            await Expect(dialog.GetByTestId($"required-{section}")).ToHaveTextAsync(driver.Text("Backups_RequiredBy", SectionName(BackupSection.Bookings)));
        }

        foreach (var section in new[] { BackupSection.BlockedTimes, BackupSection.Events, BackupSection.Announcements })
        {
            await Expect(SectionBox(dialog, section)).Not.ToBeCheckedAsync();
        }
    }

    // --- Schedule ---

    private async Task<ILocator> OpenScheduleAsync()
    {
        var page = await OpenAsync();
        _summary = await page.GetByTestId("schedule-summary").TextContentAsync();
        await Button(page.Locator("body"), "Backups_Schedule").ClickAsync();
        var dialog = Dialog(page);
        await Expect(dialog).ToBeVisibleAsync();
        return dialog;
    }

    private async Task SelectAsync(ILocator dialog, string labelKey, string option)
    {
        await dialog.GetByLabel(driver.Text(labelKey)).Last.ClickAsync();
        await (await driver.PageAsync()).GetByRole(AriaRole.Option, new() { Name = option, Exact = true }).ClickAsync();
    }

    [Given(@"^it is Monday 09:00$")]
    public void MondayNine() => Assert.Equal(driver.Day(0, 9), driver.Server.Today.AddHours(9));

    [When(@"^the user sets the schedule to weekly on (\w+) at (\d\d:\d\d) and saves$")]
    public async Task SetWeekly(string day, string time)
    {
        var dialog = await OpenScheduleAsync();
        await SelectAsync(dialog, "Backups_Frequency", driver.Text("Backups_Frequency_Weekly"));
        await SelectAsync(dialog, "Backups_Weekday", driver.Culture.DateTimeFormat.GetDayName(Enum.Parse<DayOfWeek>(day)));
        var field = dialog.GetByLabel(driver.Text("Backups_Time")).First;
        await field.FillAsync(time);
        await field.PressAsync("Tab");
        await Button(dialog, "Backups_Save").ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [Then(@"^the page shows ""([^""]+)"" and the next backup on (\w+) (\d\d:\d\d)$")]
    public async Task PageShows(string summary, string day, string time)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("schedule-summary")).ToContainTextAsync(summary);
        var next = driver.Day(ServiceStepsOffset(day), 0) + TimeSpan.Parse(time);
        await Expect(page.GetByTestId("next-run")).ToContainTextAsync(driver.InUiCulture(() => BackupText.DateTime(next, weekday: true)));
    }

    private static int ServiceStepsOffset(string day)
    {
        var offset = Service.ServiceSteps.Offset(day);
        return offset == 0 ? 7 : offset;
    }

    [When(@"^the user selects daily without a time and saves$")]
    public async Task DailyWithoutTime()
    {
        var dialog = await OpenScheduleAsync();
        await SelectAsync(dialog, "Backups_Frequency", driver.Text("Backups_Frequency_Daily"));
        var field = dialog.GetByLabel(driver.Text("Backups_Time")).First;
        await field.FillAsync("");
        await field.PressAsync("Tab");
        await Button(dialog, "Backups_Save").ClickAsync();
    }

    [Then(@"^the time field shows ""([^""]+)"" and the schedule is unchanged$")]
    public async Task TimeFieldShows(string text)
    {
        var page = await driver.PageAsync();
        await Expect(Dialog(page).GetByText(text, new() { Exact = true })).ToBeVisibleAsync();
        var admin = await driver.AdministratorAsync();
        Assert.Equal(BackupFrequency.Off, (await data.WithAsync(s => s.GetScheduleAsync())).Frequency);
    }

    // --- Download and delete ---

    private async Task<IPage> OpenWithBackupAsync()
    {
        await data.CreateAsync([BackupSection.Roles]);
        return await OpenAsync();
    }

    [When(@"^the user enters two different passwords in the download dialog$")]
    public async Task DifferentPasswords()
    {
        var page = await OpenWithBackupAsync();
        await Rows(page).First.GetByRole(AriaRole.Button, new() { Name = driver.Text("Backups_Download") }).ClickAsync();
        var dialog = Dialog(page);
        await dialog.GetByLabel(driver.Text("Backups_Password")).FillAsync("a long backup password");
        await dialog.GetByLabel(driver.Text("Backups_PasswordRepeat")).FillAsync("another long password");
    }

    [Then(@"^the message ""([^""]+)"" is shown and nothing is downloaded$")]
    public async Task PasswordsDiffer(string text)
    {
        var dialog = Dialog(await driver.PageAsync());
        await Expect(dialog.GetByText(text, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Button(dialog, "Backups_Download")).ToBeDisabledAsync();
    }

    [When(@"^the user deletes a backup and confirms$")]
    public async Task DeleteAndConfirm()
    {
        var page = await OpenWithBackupAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Rows(page).First.GetByRole(AriaRole.Button, new() { Name = driver.Text("Backups_Delete") }).ClickAsync();
        var dialog = Dialog(page);
        await Expect(dialog).ToContainTextAsync(driver.InUiCulture(() => BackupText.DateTime(driver.Day(0, 9))));
        await Button(dialog, "Backups_Delete").ClickAsync();
    }

    [Then(@"^the backup is no longer listed$")]
    public async Task NoLongerListed()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Backups_Deleted"))).ToBeVisibleAsync();
        await Expect(Rows(page).GetByTestId("kind")).ToHaveCountAsync(0);
    }

    // --- Restore ---

    private async Task<ILocator> OpenRestoreAsync()
    {
        var page = await OpenAsync();
        await Rows(page).First.GetByRole(AriaRole.Button, new() { Name = driver.Text("Backups_Restore") }).ClickAsync();
        var dialog = Dialog(page);
        await Expect(dialog).ToBeVisibleAsync();
        return dialog;
    }

    [Given(@"^a backup with (\d+) blocked times, one of them changed since and one deleted since$")]
    public async Task ThreeBlockedTimes(int count)
    {
        await driver.CreateResourceAsync("Laser cutter");
        var ids = new List<int>();
        for (var i = 0; i < count; i++)
        {
            ids.Add(await driver.CreateBlockedTimeAsync(["Laser cutter"], driver.Day(1 + i, 8), driver.Day(1 + i, 12), $"Maintenance {i + 1}"));
        }

        await data.CreateAsync([BackupSection.BlockedTimes]);
        await using var db = await driver.DbAsync();
        await db.BlockedTimes.Where(b => b.Id == ids[0]).ExecuteUpdateAsync(u => u.SetProperty(b => b.Reason, "Changed"));
        await db.BlockedTimes.Where(b => b.Id == ids[1]).ExecuteDeleteAsync();
    }

    [When(@"^the user opens the restore dialog and selects blocked times$")]
    public async Task SelectBlockedTimes()
    {
        var dialog = await OpenRestoreAsync();
        await SectionBox(dialog, BackupSection.BlockedTimes).CheckAsync();
    }

    [Then(@"^the blocked times row shows (\d+) new, (\d+) identical, (\d+) conflicting$")]
    public async Task RowShows(int added, int identical, int conflicting)
    {
        var row = Dialog(await driver.PageAsync()).GetByTestId($"preview-{BackupSection.BlockedTimes}");
        await Expect(row.GetByTestId("new")).ToHaveTextAsync(added.ToString());
        await Expect(row.GetByTestId("identical")).ToHaveTextAsync(identical.ToString());
        await Expect(row.GetByTestId("conflicting")).ToHaveTextAsync(conflicting.ToString());
    }

    [Given(@"^a backup in which ""Laser cutter"" has (\d+) instances and the system has (\d+)$")]
    public Task InstancesDiffer(int backup, int system) => data.InstancesDifferAsync();

    [When(@"^the user opens the conflicts of the resources section$")]
    public async Task OpenConflicts()
    {
        var dialog = await OpenRestoreAsync();
        await SectionBox(dialog, BackupSection.Resources).CheckAsync();
        await dialog.GetByTestId($"preview-{BackupSection.Resources}").GetByTestId("conflicting").GetByText("1").ClickAsync();
    }

    [Then(@"^""([^""]+)"" is listed with instances (\d+) in the backup and (\d+) in the system$")]
    public async Task ConflictListed(string label, int backup, int system)
    {
        var conflict = (await driver.PageAsync()).GetByTestId("conflict").Filter(new() { HasText = label });
        await Expect(conflict.GetByRole(AriaRole.Row).Filter(new() { HasText = "Instances" }))
            .ToHaveTextAsync(new System.Text.RegularExpressions.Regex($"Instances\\s*{backup}\\s*{system}"));
    }

    [When(@"^the user cancels the confirmation$")]
    public async Task CancelConfirmation()
    {
        await driver.CreateResourceAsync("Laser cutter");
        await data.CreateAsync([BackupSection.Resources]);
        await data.SetInstancesAsync("Laser cutter", 3);
        var dialog = await OpenRestoreAsync();
        _before = await data.SnapshotAsync();
        await SectionBox(dialog, BackupSection.Resources).CheckAsync();
        await Expect(dialog.GetByTestId($"preview-{BackupSection.Resources}")).ToBeVisibleAsync();
        await Button(dialog, "Backups_Run").ClickAsync();
        var confirm = Dialog(await driver.PageAsync()).Filter(new() { HasText = driver.Text("Backups_Confirm_Text") });
        await Expect(confirm).ToBeVisibleAsync();
        await Button(confirm, "Backups_Cancel").ClickAsync();
        await Expect(Dialog(await driver.PageAsync())).ToHaveCountAsync(0);
    }

    [Then(@"^no data is changed and no backup of kind ""before restore"" is created$")]
    public async Task NothingChanged()
    {
        Assert.Equal(_before, await data.SnapshotAsync());
        Assert.DoesNotContain(await data.ListAsync(), b => b.Kind == BackupKind.BeforeRestore);
    }

    [Given(@"^a backup without the resource ""([^""]+)"", which now has (\d+) bookings$")]
    public async Task ResourceAddedSince(string resource, int count)
    {
        await driver.CreateResourceAsync("Laser cutter");
        await data.CreateAsync([BackupSection.Resources]);
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.CreateResourceAsync(resource);
        for (var i = 0; i < count; i++)
        {
            await driver.BookAsync("jdoe", resource, driver.Day(7 * i + 1, 13), driver.Day(7 * i + 1, 14));
        }
    }

    [When(@"^the user restores only the resources section with ""delete"" for records only in the system$")]
    public async Task RestoreResourcesWithDelete()
    {
        var dialog = await OpenRestoreAsync();
        await SectionBox(dialog, BackupSection.Resources).CheckAsync();
        var row = dialog.GetByTestId($"preview-{BackupSection.Resources}");
        await Expect(row).ToBeVisibleAsync();
        await SelectAsync(row, "Backups_OnlyInSystem_Label", driver.Text("Backups_Strategy_Delete"));
        await Button(dialog, "Backups_Run").ClickAsync();
    }

    [Then(@"^the confirmation states that bookings \((\d+)\) are deleted as well$")]
    public async Task ConfirmationNamesCascade(int count)
    {
        var confirm = Dialog(await driver.PageAsync()).Filter(new() { HasText = driver.Text("Backups_Confirm_Text") });
        var expected = string.Format(driver.Culture, driver.Text("Backups_Confirm_Cascade"), $"{driver.Text("Backups_Section_Bookings")} ({count})");
        await Expect(confirm).ToContainTextAsync(expected);
    }

    // --- Maintenance ---

    [Given(@"^a restore is running$")]
    public async Task RestoreRunning()
    {
        // Arranged and signed in before: the restore rejects other changes.
        await driver.EnsureUserAsync("jdoe", Permissions.BookResources);
        await driver.CreateResourceAsync("Laser cutter");
        await driver.CreateResourceAsync("Prusa MK4");
        await driver.SignInAsync("jdoe");
        await data.HoldRestoreLockAsync();
    }

    [Then(@"^the maintenance notice is shown$")]
    public async Task NoticeShown() =>
        await Expect((await driver.PageAsync()).GetByTestId("maintenance-notice")).ToHaveTextAsync(driver.Text("Maintenance_Notice"),
            new() { Timeout = 10_000 });
}
