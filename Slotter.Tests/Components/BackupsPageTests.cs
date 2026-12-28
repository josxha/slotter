using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Backups;
using Slotter.Bookables;
using Slotter.Components.Layout;
using Slotter.Components.Pages.Backups;

namespace Slotter.Tests.Components;

/// <summary>The backups page and its dialogs (backup-management-ui).</summary>
public sealed class BackupsPageTests : PageTestContext
{
    private int _laser;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        _laser = await ResourceAsync("Laser cutter", r => r.Instances = 2);
    }

    private Task<BackupInfo> CreateAsync(params BackupSection[] sections) =>
        WithAsync<BackupService, BackupInfo>(async s => (await s.CreateAsync(User, sections, false)).Value!);

    private Task<IReadOnlyList<BackupInfo>> ListAsync() =>
        WithAsync<BackupService, IReadOnlyList<BackupInfo>>(async s => (await s.ListAsync(User)).Value!);

    private Task SetInstancesAsync(int instances) =>
        DbAsync(db => db.Set<Resource>().Where(r => r.Id == _laser).ExecuteUpdateAsync(u => u.SetProperty(r => r.Instances, instances)));

    private Task<int> InstancesAsync() => DbAsync(db => db.Set<Resource>().Where(r => r.Id == _laser).Select(r => r.Instances).SingleAsync());

    private Task ClickRowAsync(IRenderedComponent<BackupsPage> page, string label) =>
        page.InvokeAsync(() => page.FindAll("[data-testid='backup-list'] tbody tr button").First(b => b.GetAttribute("aria-label") == label)
            .ClickAsync(new MouseEventArgs()));

    private Task CheckSectionAsync(string section) =>
        Dialogs!.InvokeAsync(() => Dialogs!.Find($"[data-testid='section-{section}']").ChangeAsync(new ChangeEventArgs { Value = true }));

    [Fact]
    public async Task Create_backup_with_dependencies()
    {
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => Assert.Contains("No scheduled backups", page.Find("[data-testid='schedule-summary']").TextContent));
        var create = ClickAsync(page, "Create backup");
        Dialogs!.WaitForAssertion(() => Dialogs!.Find("[data-testid='section-picker']"));

        // Only bookings: users, resources and roles are required by it.
        foreach (var section in BackupCatalog.DefaultSections.Where(s => s != BackupSection.Bookings).Reverse())
        {
            var box = Dialogs!.Find($"[data-testid='section-{section}']");
            if (!box.HasAttribute("disabled"))
            {
                await Dialogs!.InvokeAsync(() => box.ChangeAsync(new ChangeEventArgs { Value = false }));
            }
        }

        Dialogs!.WaitForAssertion(() => Assert.Contains("required by Bookings", Dialogs!.Find("[data-testid='required-Users']").TextContent));
        await Dialogs!.InvokeAsync(() => Dialogs!.Find("[data-testid='without-secrets']").ChangeAsync(new ChangeEventArgs { Value = true }));
        await AnswerDialogAsync("Create backup");
        await create;

        var backup = Assert.Single(await ListAsync());
        Assert.Equal([BackupSection.Roles, BackupSection.Users, BackupSection.Resources, BackupSection.Budgets, BackupSection.Bookings], backup.Sections);
        Assert.True(backup.WithoutSecrets);
        Assert.Contains("Backup created", StatusMessages());
        page.WaitForAssertion(() => Assert.Contains("One-time", page.Find("[data-testid='kind']").TextContent));
        Assert.Contains("without passwords", page.Find("[data-testid='backup-list']").TextContent);
    }

    [Fact]
    public async Task Schedule_is_checked_and_saved()
    {
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='schedule-summary']"));
        var open = ClickAsync(page, "Schedule");
        Dialogs!.WaitForAssertion(() => Assert.Contains("aria-label=\"Frequency\"", Dialogs!.Markup));
        await SelectAsync(Dialogs!, "Frequency", "Every N hours");
        Dialogs!.WaitForAssertion(() => Field(Dialogs!, "Hours"));

        await SelectAsync(Dialogs!, "Frequency", "Weekly");
        await SelectAsync(Dialogs!, "Weekday", "Sunday");
        await FillAsync(Dialogs!, "Keep the newest N scheduled backups", "3");
        await FillAsync(Dialogs!, "Delete backups older than N days", "30");
        await ClickAsync(Dialogs!, "Save");
        await open;

        page.WaitForAssertion(() => Assert.Equal("Weekly on Sunday at 03:00, keep 3, delete after 30 days",
            page.Find("[data-testid='schedule-summary']").TextContent.Trim()));
        Assert.Contains(BackupText.DateTime(Monday.AddDays(6).AddHours(3), weekday: true), page.Find("[data-testid='next-run']").TextContent);
        Assert.Contains("Schedule saved", StatusMessages());
    }

    [Fact]
    public async Task Schedule_needs_a_time()
    {
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='schedule-summary']"));
        _ = ClickAsync(page, "Schedule");
        Dialogs!.WaitForAssertion(() => Assert.Contains("aria-label=\"Frequency\"", Dialogs!.Markup));
        await SelectAsync(Dialogs!, "Frequency", "Daily");
        await FillAsync(Dialogs!, "Time", "");
        await ClickAsync(Dialogs!, "Save");
        Dialogs!.WaitForAssertion(() => Assert.Contains("Enter a time", Dialogs!.Markup));
        Assert.Equal(BackupFrequency.Off, (await WithAsync<BackupService, BackupSchedule>(s => s.GetScheduleAsync())).Frequency);
    }

    [Fact]
    public async Task Download_needs_matching_passwords()
    {
        var backup = await CreateAsync(BackupSection.Roles);
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='kind']"));
        await ClickRowAsync(page, "Download");
        Dialogs!.WaitForAssertion(() => Assert.Equal($"/backups/files/{backup.FileName}", Dialogs!.Find("form").GetAttribute("action")));

        await TypeAsync(Dialogs!, "Password (optional)", "short");
        Dialogs!.WaitForAssertion(() => Assert.Contains("at least 12 characters", Dialogs!.Markup));
        await TypeAsync(Dialogs!, "Password (optional)", "a long backup password");
        await TypeAsync(Dialogs!, "Repeat password", "another long password");
        Dialogs!.WaitForAssertion(() => Assert.Contains("The passwords do not match", Dialogs!.Markup));
        Assert.True(Dialogs!.FindAll("button").Single(b => b.TextContent.Trim() == "Download").HasAttribute("disabled"));

        await TypeAsync(Dialogs!, "Repeat password", "a long backup password");
        Dialogs!.WaitForAssertion(() =>
            Assert.False(Dialogs!.FindAll("button").Single(b => b.TextContent.Trim() == "Download").HasAttribute("disabled")));
        Assert.Equal("a long backup password", Dialogs!.Find("input[name='password']").GetAttribute("value"));
        await ClickAsync(Dialogs!, "Download");
        Dialogs!.WaitForAssertion(() => Assert.Empty(Dialogs!.FindAll("form")));
    }

    [Fact]
    public async Task Delete_after_confirmation()
    {
        await CreateAsync(BackupSection.Roles);
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='kind']"));
        var delete = ClickRowAsync(page, "Delete");
        Dialogs!.WaitForAssertion(() => Assert.Contains($"Delete the backup of {BackupText.DateTime(Monday.AddHours(9))}?", Dialogs!.Markup));
        await AnswerDialogAsync("Delete");
        await delete;

        Assert.Empty(await ListAsync());
        page.WaitForAssertion(() => Assert.Contains("No backups yet.", page.Markup));
    }

    [Fact]
    public async Task Restore_with_preview_conflicts_and_confirmation()
    {
        await CreateAsync(BackupSection.Resources);
        await SetInstancesAsync(3);
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='kind']"));
        var restore = ClickRowAsync(page, "Restore");
        Dialogs!.WaitForAssertion(() => Dialogs!.Find("[data-testid='section-Resources']"));
        await CheckSectionAsync("Resources");

        Dialogs!.WaitForAssertion(() => Assert.Equal("1", Dialogs!.Find("[data-testid='preview-Resources'] [data-testid='conflicting']").TextContent.Trim()));
        await Dialogs!.InvokeAsync(() => Dialogs!.Find("[data-testid='preview-Resources'] [data-testid='conflicting'] .mud-link").ClickAsync(new MouseEventArgs()));
        Dialogs!.WaitForAssertion(() => Assert.Contains("Laser cutter", Dialogs!.Find("[data-testid='conflict']").TextContent));
        Assert.Contains("Instances", Dialogs!.Find("[data-testid='conflict']").TextContent);
        await ClickAsync(Dialogs!, "Close");

        // Roles come with resources; the second row is resources.
        await SelectAsync(Dialogs!, "Conflicting records", "Prefer backup", 1);
        await ClickAsync(Dialogs!, "Restore");
        Dialogs!.WaitForAssertion(() => Assert.Contains("A backup of the current state is created first", Dialogs!.Markup));
        Assert.Contains("Resources: Prefer backup", Dialogs!.Markup);
        await AnswerDialogAsync("Restore");
        await restore;

        page.WaitForAssertion(() => Assert.Contains("Restore finished", page.Find("[data-testid='restore-outcome']").TextContent));
        Assert.Equal(2, await InstancesAsync());
        Assert.Contains(await ListAsync(), b => b.Kind == BackupKind.BeforeRestore);
    }

    [Fact]
    public async Task Cancelled_confirmation_changes_nothing()
    {
        await CreateAsync(BackupSection.Resources);
        await SetInstancesAsync(3);
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='kind']"));
        var restore = ClickRowAsync(page, "Restore");
        Dialogs!.WaitForAssertion(() => Dialogs!.Find("[data-testid='section-Resources']"));
        await CheckSectionAsync("Resources");
        Dialogs!.WaitForAssertion(() => Dialogs!.Find("[data-testid='preview-Resources']"));
        await ClickAsync(Dialogs!, "Restore");
        await AnswerDialogAsync("Cancel");
        await restore;

        Assert.Equal(3, await InstancesAsync());
        Assert.DoesNotContain(await ListAsync(), b => b.Kind == BackupKind.BeforeRestore);
    }

    private string PathOf(BackupInfo backup) => Path.Combine(App.Services.GetRequiredService<BackupService>().Directory, backup.FileName);

    [Fact]
    public async Task Delete_can_be_cancelled_and_reports_a_missing_file()
    {
        var backup = await CreateAsync(BackupSection.Roles);
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='kind']"));
        var delete = ClickRowAsync(page, "Delete");
        await AnswerDialogAsync("Cancel");
        await delete;
        Assert.Single(await ListAsync());

        delete = ClickRowAsync(page, "Delete");
        File.Delete(PathOf(backup));
        await AnswerDialogAsync("Delete");
        await delete;
        page.WaitForAssertion(() => Assert.NotEmpty(StatusMessages()));
        Assert.DoesNotContain("Backup deleted", StatusMessages());
    }

    [Fact]
    public async Task Preview_and_restore_report_problems()
    {
        var backup = await CreateAsync(BackupSection.Roles, BackupSection.EventLog);
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='kind']"));
        var restore = ClickRowAsync(page, "Restore");
        Dialogs!.WaitForAssertion(() => Dialogs!.Find("[data-testid='section-EventLog']"));

        // The event log has no strategies.
        await CheckSectionAsync("EventLog");
        Dialogs!.WaitForAssertion(() => Assert.Equal("2", Dialogs!.Find("[data-testid='preview-EventLog'] td[colspan]").GetAttribute("colspan")));
        await Dialogs!.InvokeAsync(() => Dialogs!.Find("[data-testid='section-EventLog']").ChangeAsync(new ChangeEventArgs { Value = false }));
        Dialogs!.WaitForAssertion(() => Assert.Empty(Dialogs!.FindAll("[data-testid='restore-preview']")));

        // A file that is damaged after it was listed.
        await File.WriteAllTextAsync(PathOf(backup), "not a backup");
        await CheckSectionAsync("Roles");
        Dialogs!.WaitForAssertion(() => Assert.NotEmpty(Dialogs!.FindAll(".mud-alert")));
        Assert.Empty(Dialogs!.FindAll("[data-testid='restore-preview']"));
        await ClickAsync(Dialogs!, "Cancel");
        await restore;
    }

    [Fact]
    public async Task Failed_restore_is_reported()
    {
        var backup = await CreateAsync(BackupSection.Resources);
        await SetInstancesAsync(3);
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='kind']"));
        var restore = ClickRowAsync(page, "Restore");
        Dialogs!.WaitForAssertion(() => Dialogs!.Find("[data-testid='section-Resources']"));
        await CheckSectionAsync("Resources");
        Dialogs!.WaitForAssertion(() => Dialogs!.Find("[data-testid='preview-Resources']"));
        await ClickAsync(Dialogs!, "Restore");
        File.Delete(PathOf(backup));
        await AnswerDialogAsync("Restore");
        await restore;

        page.WaitForAssertion(() => Assert.NotEmpty(StatusMessages()));
        Assert.Empty(page.FindAll("[data-testid='restore-outcome']"));
        Assert.Equal(3, await InstancesAsync());
    }

    [Fact]
    public async Task Upload_and_restore()
    {
        var backup = await CreateAsync(BackupSection.Roles);
        var bytes = await File.ReadAllBytesAsync(Path.Combine(App.Services.GetRequiredService<BackupService>().Directory, backup.FileName));
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='kind']"));
        _ = ClickAsync(page, "Upload and restore");
        Dialogs!.WaitForAssertion(() => Dialogs!.FindComponent<InputFile>());

        Dialogs!.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("not a backup", "broken.zip"));
        await ClickAsync(Dialogs!, "Upload");
        Dialogs!.WaitForAssertion(() => Assert.Contains("The backup file is damaged.", Dialogs!.Markup));

        Dialogs!.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(bytes, "backup.zip"));
        await ClickAsync(Dialogs!, "Upload");
        Dialogs!.WaitForAssertion(() => Dialogs!.Find("[data-testid='section-Roles']"));
        Assert.Contains(await ListAsync(), b => b.Kind == BackupKind.Uploaded);
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-testid='kind']").Count));
    }

    [Fact]
    public async Task Restore_only_user_sees_no_create_button()
    {
        await CreateAsync(BackupSection.Roles);
        await SignInAsync("restorer", Permissions.RestoreBackups);
        var page = RenderPage<BackupsPage>();
        page.WaitForAssertion(() => page.Find("[data-testid='kind']"));
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Trim() is "Create backup" or "Schedule");
        Assert.Contains(page.FindAll("button"), b => b.GetAttribute("aria-label") == "Restore");
        Assert.DoesNotContain(page.FindAll("button"), b => b.GetAttribute("aria-label") is "Download" or "Delete");
    }

    [Fact]
    public async Task Maintenance_notice_follows_the_monitor()
    {
        var monitor = App.Services.GetRequiredService<MaintenanceMonitor>();
        Context.Services.AddSingleton(monitor);
        var notice = Context.Render<MaintenanceNotice>();
        Assert.Empty(notice.FindAll("[data-testid='maintenance-notice']"));
        await notice.InvokeAsync(() => monitor.Set(true));
        notice.WaitForAssertion(() => Assert.Contains("a restore is running", notice.Find("[data-testid='maintenance-notice']").TextContent));
        await notice.InvokeAsync(() => monitor.Set(false));
        notice.WaitForAssertion(() => Assert.Empty(notice.FindAll("[data-testid='maintenance-notice']")));
    }

    [Fact]
    public void Newer_format_text_names_both_versions() =>
        Assert.Contains($"format version {BackupFormat.CurrentVersion + 1}; this version supports format version {BackupFormat.CurrentVersion}",
            BackupText.Problem(Context.Services.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<Slotter.Resources.AppStrings>>(),
                BackupProblem.NewerFormat, $"Backup format version {BackupFormat.CurrentVersion + 1} is newer than the supported version {BackupFormat.CurrentVersion}."));

    [Theory]
    [InlineData(BackupProblem.PasswordTooShort, null, "at least 12 characters")]
    [InlineData(BackupProblem.TooLarge, null, "larger than 1 MB")]
    [InlineData(BackupProblem.RecordFailed, "Booking 5", "could not be restored: Booking 5")]
    public void Problem_texts(BackupProblem problem, string? message, string expected) =>
        Assert.Contains(expected, BackupText.Problem(Context.Services.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<Slotter.Resources.AppStrings>>(),
            problem, message, 1024 * 1024));

    [Fact]
    public void Sizes() => Assert.Equal(["10 B", "1.5 KB", "2 MB"], [BackupText.Size(10), BackupText.Size(1536), BackupText.Size(2 * 1024 * 1024)]);
}
