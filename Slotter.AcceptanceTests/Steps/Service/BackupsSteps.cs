using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Backups;
using Slotter.Bookables;
using Slotter.Components.Pages.Backups;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Resources;
using Microsoft.Extensions.Localization;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Backups through <see cref="BackupService"/> and <see cref="BackupScheduler"/>. The caller is the administrator unless a step names one.
/// Today is Monday 2030-01-14 09:00.
/// </summary>
[Binding]
[Scope(Feature = "backups")]
public sealed class BackupsSteps(SlotterDriver driver, ServiceSteps service, BackupData data, EmailTemplateSteps templates, WikiData wiki,
    ProjectData projects, QuizData quizzes)
{
    private const string Password = "a long backup password";

    private BackupProblem? _problem;
    private string? _message;
    private string? _before;
    private int _count;
    private IReadOnlyList<BackupInfo> _listBefore = [];
    private RestorePreview? _preview;
    private readonly List<int> _ids = [];

    private BackupService Service => driver.Server.Services.GetRequiredService<BackupService>();

    private string Text(BackupProblem problem, string? message) =>
        ServiceSteps.InEnglish(() => BackupText.Problem(driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>(), problem, message));

    private void Fail<T>(BackupResult<T> result)
    {
        Assert.False(result.Succeeded, "The operation succeeded.");
        (_problem, _message) = (result.Problem, result.Message);
    }

    private void ExpectRejected(string text)
    {
        Assert.NotNull(_problem);
        Assert.Contains(text, Text(_problem!.Value, _message), StringComparison.OrdinalIgnoreCase);
    }

    private async Task ExpectUnchangedAsync()
    {
        Assert.Equal(_before, await data.SnapshotAsync());
        Assert.DoesNotContain(await data.ListAsync(), b => b.Kind == BackupKind.BeforeRestore);
    }

    private async Task RestoreAsync(IReadOnlyList<BackupSection> sections, bool preferBackup = false, bool delete = false)
    {
        var result = await data.RestoreAsync(sections, preferBackup, delete);
        if (!result.Succeeded)
        {
            Fail(result);
        }
    }

    private async Task<BackupSchedule> ScheduleAsync() => await Service.GetScheduleAsync();

    private async Task SaveScheduleAsync(BackupSchedule schedule, string? actor = null)
    {
        var principal = actor is null ? await driver.AdministratorAsync() : driver.Principal(actor);
        var result = await data.WithAsync(s => s.SaveScheduleAsync(principal, schedule));
        if (!result.Succeeded)
        {
            Fail(result);
        }
    }

    /// <summary>Runs the scheduler at local time <paramref name="local"/> and waits for a backup it (or its timer) started.</summary>
    private async Task RunSchedulerAtAsync(DateTime local)
    {
        driver.Server.SetLocal(local);
        await driver.Server.Services.GetRequiredService<BackupScheduler>().RunDueAsync();
    }

    private async Task<List<BackupInfo>> ScheduledAsync() => (await data.ListAsync()).Where(b => b.Kind == BackupKind.Scheduled).ToList();

    private static BackupSchedule Daily(int keep = BackupSchedule.DefaultKeepLast, int? maxAge = null) =>
        new() { Frequency = BackupFrequency.Daily, Time = new TimeOnly(3, 0), KeepLast = keep, MaxAgeDays = maxAge };

    // --- Permissions ---

    [Given(@"^""(\w+)"" holds every permission but not ""([^""]+)""$")]
    public async Task EveryPermissionBut(string userName, string permission)
    {
        var excluded = Permissions.All.Single(p => ServiceSteps.InEnglish(() =>
            driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>()[$"Permission_{p}"].Value) == permission);
        await driver.CreateUserAsync(userName, [.. Permissions.All.Where(p => p != excluded)], act: false);
    }

    [When(@"^""(\w+)"" creates a backup$")]
    public async Task UserCreates(string userName)
    {
        var principal = driver.Principal(userName);
        var result = await data.WithAsync(s => s.CreateAsync(principal, BackupCatalog.DefaultSections, false));
        if (!result.Succeeded)
        {
            Fail(result);
        }
    }

    [Then(@"^the backup is rejected and no file is stored$")]
    public async Task BackupRejected()
    {
        Assert.Equal(BackupProblem.NotPermitted, _problem);
        Assert.Empty(await data.ListAsync());
    }

    [When(@"^""(\w+)"" restores a stored backup$")]
    public async Task UserRestores(string userName)
    {
        await driver.CreateResourceAsync("Laser cutter");
        await data.CreateAsync();
        await driver.CreateResourceAsync("Prusa MK4");
        _before = await data.SnapshotAsync();
        var result = await data.RestoreAsync(BackupCatalog.DefaultSections, preferBackup: true, delete: true, actor: driver.Principal(userName));
        if (!result.Succeeded)
        {
            Fail(result);
        }
    }

    [Then(@"^the restore is rejected and no data is changed$")]
    public async Task RestoreRejected()
    {
        Assert.Equal(BackupProblem.NotPermitted, _problem);
        await ExpectUnchangedAsync();
    }

    // --- Sections ---

    [When(@"^a backup of the sections? (.+) is created$")]
    public Task BackupOfSections(string sections) => data.CreateAsync(BackupData.Sections(sections));

    [Then(@"^the backup contains these two sections and no users or bookings$")]
    public void TwoSections() => Assert.Equal([BackupSection.Roles, BackupSection.Resources], data.Backup!.Sections.Order());

    [Then(@"^the backup contains the sections (.+)$")]
    public void ContainsSections(string sections) => Assert.Equal(BackupData.Sections(sections).Order(), data.Backup!.Sections.Order());

    [When(@"^a backup of the section email templates is restored on another system$")]
    public async Task EmailTemplatesToOtherSystem()
    {
        await data.CreateAsync([BackupSection.EmailTemplates]);
        await data.FromOtherInstanceAsync();
        await using (var db = await driver.DbAsync())
        {
            await db.EmailTemplates.ExecuteDeleteAsync();
        }

        await RestoreAsync([BackupSection.EmailTemplates]);
    }

    [Given(@"^the page ""([^""]+)"" with two versions, under the resource ""([^""]+)""$")]
    public async Task WikiPageWithVersions(string title, string resource)
    {
        await wiki.CreateAsync(title, "<p>Wear goggles</p>", resource: resource);
        Assert.True((await wiki.ChangeAsync(title, p => p.Content = "<p>Wear goggles and gloves</p>")).Succeeded);
    }

    [When(@"^a backup of the section wiki is restored on another system$")]
    public async Task WikiToOtherSystem()
    {
        await data.CreateAsync([BackupSection.Wiki]);
        await data.FromOtherInstanceAsync();
        await using (var db = await driver.DbAsync())
        {
            await db.WikiPages.ExecuteDeleteAsync();
        }

        await RestoreAsync([BackupSection.Wiki]);
    }

    [Given(@"^the wallet of ""(\w+)"" with a credit and a payment for a booking$")]
    public async Task WalletWithPayment(string userName)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.CreditWalletAsync(userName, 50m);
        await driver.CreateResourceAsync("Laser cutter", configure: r =>
        {
            r.Price = 12m;
            r.PriceUnit = PriceUnit.Hour;
        });
        var start = driver.Day(0, 12);
        var request = new Bookings.BookingRequest(driver.User(userName).Id, start, start.AddHours(1), driver.Resource("Laser cutter"), [], null,
            UseWallet: true);
        var result = await driver.WithAsync<Bookings.BookingService, Bookings.BookingResult>(s => s.CreateAsync(driver.Principal(userName), request));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        _walletBefore = await WalletTransactionsAsync(userName);
        Assert.Equal(2, _walletBefore.Count);
    }

    [When(@"^a backup of the section wallets is restored on another system$")]
    public async Task WalletsToOtherSystem()
    {
        await data.CreateAsync([BackupSection.Wallets]);
        await data.FromOtherInstanceAsync();
        await using (var db = await driver.DbAsync())
        {
            await db.WalletTransactions.ExecuteDeleteAsync();
        }

        await RestoreAsync([BackupSection.Wallets]);
    }

    [Then(@"^the wallet of ""(\w+)"" there has the same transactions and balance$")]
    public async Task WalletRestored(string userName)
    {
        Assert.Null(_problem);
        Assert.Equal(_walletBefore, await WalletTransactionsAsync(userName));
        var admin = await driver.AdministratorAsync();
        var wallet = await driver.WithAsync<Wallets.WalletService, Wallets.WalletView?>(s => s.GetAsync(admin, driver.User(userName).Id));
        Assert.Equal(38m, wallet!.Balance);
    }

    private List<(Wallets.WalletTransactionKind, decimal, int?, DateTime)> _walletBefore = [];

    private async Task<List<(Wallets.WalletTransactionKind, decimal, int?, DateTime)>> WalletTransactionsAsync(string userName)
    {
        var userId = driver.User(userName).Id;
        await using var db = await driver.DbAsync();
        return (await db.WalletTransactions.AsNoTracking().Where(t => t.UserId == userId).OrderBy(t => t.At).ThenBy(t => t.Kind)
                .Select(t => new { t.Kind, t.Amount, t.BookingId, t.At }).ToListAsync())
            .Select(t => (t.Kind, t.Amount, t.BookingId, t.At)).ToList();
    }

    [Then(@"^""([^""]+)"" exists there with both versions under the resource ""([^""]+)""$")]
    public async Task WikiPageRestored(string title, string resource)
    {
        Assert.Null(_problem);
        await using var db = await driver.DbAsync();
        var page = await db.WikiPages.AsNoTracking().SingleAsync(p => p.Title == title);
        Assert.Equal("<p>Wear goggles and gloves</p>", page.Content);
        Assert.Equal(driver.Resource(resource), page.ResourceId);
        Assert.Equal(["<p>Wear goggles and gloves</p>", "<p>Wear goggles</p>"],
            (await wiki.VersionsAsync(title)).Select(v => v.Content));
    }

    [Given(@"^the project ""([^""]+)"" with members ""(\w+)"" and ""(\w+)"", one bill of materials item, two versions and its rebuild ""([^""]+)""$")]
    public async Task ProjectWithRebuild(string title, string first, string second, string rebuild)
    {
        await projects.CreateAsync(title, "<p>Cut from 3 mm plywood</p>", members: [first, second], items: ProjectData.Item("Plywood 3 mm", 2));
        Assert.True((await projects.ChangeAsync(title, second, p => p.Content = "<p>Cut from 4 mm plywood</p>")).Succeeded);
        Assert.True((await projects.RebuildAsync(title, second, rebuild)).Succeeded);
    }

    [When(@"^a backup of the section projects is restored on another system$")]
    public async Task ProjectsToOtherSystem()
    {
        await data.CreateAsync([BackupSection.Projects]);
        await data.FromOtherInstanceAsync();
        await using (var db = await driver.DbAsync())
        {
            await db.Projects.ExecuteDeleteAsync();
        }

        await RestoreAsync([BackupSection.Projects]);
    }

    [Then(@"^""([^""]+)"" exists there with both members, the item, both versions and ""([^""]+)"" is its rebuild$")]
    public async Task ProjectRestored(string title, string rebuild)
    {
        Assert.Null(_problem);
        await using var db = await driver.DbAsync();
        var project = await db.Projects.AsNoTracking().Include(p => p.Items).Include(p => p.Members)
            .SingleAsync(p => p.Title == title);
        Assert.Equal("<p>Cut from 4 mm plywood</p>", project.Content);
        Assert.Equal([("Plywood 3 mm", 2)], project.Items.Select(i => (i.Name, i.Count)));
        Assert.Equal(new[] { driver.User("anna").Id, driver.User("jdoe").Id }.Order(), project.Members.Select(m => m.UserId).Order());
        Assert.Equal(["<p>Cut from 4 mm plywood</p>", "<p>Cut from 3 mm plywood</p>"],
            await db.ProjectVersions.Where(v => v.ProjectId == project.Id).OrderByDescending(v => v.Number).Select(v => v.Content).ToListAsync());
        Assert.Equal(project.Id, (await db.Projects.AsNoTracking().SingleAsync(p => p.Title == rebuild)).OriginalId);
    }

    [Given(@"^the quiz ""([^""]+)"" drawing from the pool ""([^""]+)"" and an attempt of ""(\w+)""$")]
    public async Task QuizWithAttempt(string quiz, string pool, string userName)
    {
        await quizzes.QuizAsync(quiz, [(pool, 2)]);
        await quizzes.TakeAsync(userName, quiz, 1);
    }

    [When(@"^a backup of the section quizzes is restored on another system$")]
    public async Task QuizzesToOtherSystem()
    {
        await data.CreateAsync([BackupSection.Quizzes]);
        await data.FromOtherInstanceAsync();
        await using (var db = await driver.DbAsync())
        {
            await db.QuizAttempts.ExecuteDeleteAsync();
            await db.QuizPools.ExecuteDeleteAsync();
            await db.Quizzes.ExecuteDeleteAsync();
            await db.QuestionPools.ExecuteDeleteAsync();
        }

        await RestoreAsync([BackupSection.Quizzes]);
    }

    [Then(@"^""([^""]+)"", ""([^""]+)"" with its questions and the attempt of ""(\w+)"" exist there$")]
    public async Task QuizRestored(string quiz, string pool, string userName)
    {
        Assert.Null(_problem);
        await using var db = await driver.DbAsync();
        var restoredPool = await db.QuestionPools.AsNoTracking().Include(p => p.Questions).SingleAsync(p => p.Name == pool);
        Assert.Equal([$"{pool} question 1", $"{pool} question 2"], restoredPool.Questions.Select(q => q.Text).Order());
        var restored = await db.Quizzes.AsNoTracking().Include(q => q.Pools).SingleAsync(q => q.Name == quiz);
        Assert.Equal([(restoredPool.Id, 2)], restored.Pools.Select(p => (p.PoolId, p.QuestionCount)));
        var attempt = await db.QuizAttempts.AsNoTracking().SingleAsync(a => a.QuizId == restored.Id);
        Assert.Equal((driver.User(userName).Id, 50, 2), (attempt.UserId, attempt.Score, attempt.Questions.Count));
    }

    [Then(@"^the (English|German) ""([^""]+)"" template is customized there with the same subject, body and action label$")]
    public async Task TemplateRestored(string language, string name)
    {
        Assert.Null(_problem);
        var (type, culture) = (EmailTemplateSteps.TypeOf(name), EmailTemplateSteps.CultureOf(language));
        var saved = templates.Saved[(type, culture)];
        await using var db = await driver.DbAsync();
        var restored = await db.EmailTemplates.SingleAsync();
        Assert.Equal((type, culture), (restored.Type, restored.Culture));
        Assert.Equal((saved.Subject, Slotter.Email.EmailHtml.Sanitize(saved.BodyHtml), saved.ActionLabel),
            (restored.Subject, restored.BodyHtml, restored.ActionLabel));
    }

    private Events.EventTemplateSummary? _template;

    [Given(@"^the template ""([^""]+)""$")]
    public async Task EventTemplate(string name)
    {
        var laser = await driver.CreateResourceAsync("Laser cutter");
        var admin = await driver.AdministratorAsync();
        var input = new Events.EventTemplateInput(name, "Safety first", 90, 5, 12.5m,
            [new Events.EventResourceInput(laser, Events.EventResourceMode.Use, null)],
            new Events.EventRegistrationInput(true, Questions: [new Events.EventQuestionInput("I passed the online quiz", Bookings.BookingAttributeType.Checkbox, true)]));
        var result = await driver.WithAsync<Events.EventTemplateService, Events.EventResult>(s => s.SaveAsync(admin, null, input));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        _template = await driver.WithAsync<Events.EventTemplateService, Events.EventTemplateSummary?>(s => s.GetAsync(admin, result.Id!.Value));
    }

    [When(@"^a backup of the section events is restored on another system$")]
    public async Task EventsToOtherSystem()
    {
        await data.CreateAsync([BackupSection.Events]);
        await data.FromOtherInstanceAsync();
        await using (var db = await driver.DbAsync())
        {
            await db.EventTemplates.ExecuteDeleteAsync();
        }

        await RestoreAsync([BackupSection.Events]);
    }

    [Then(@"^the template ""([^""]+)"" exists there with the same values$")]
    public async Task EventTemplateRestored(string name)
    {
        Assert.Null(_problem);
        var admin = await driver.AdministratorAsync();
        var restored = Assert.Single((await driver.WithAsync<Events.EventTemplateService, List<Events.EventTemplateSummary>?>(s => s.GetAllAsync(admin)))!);
        Assert.Equal(name, restored.Name);
        Assert.Equal((_template!.Description, _template.DurationMinutes, _template.Places, _template.Fee, _template.RegistrationEnabled),
            (restored.Description, restored.DurationMinutes, restored.Places, restored.Fee, restored.RegistrationEnabled));
        Assert.Equal(_template.Resources.Select(r => (r.ResourceId, r.Mode)), restored.Resources.Select(r => (r.ResourceId, r.Mode)));
        Assert.Equal(_template.Questions.Select(q => (q.Label, q.Type, q.Required)), restored.Questions.Select(q => (q.Label, q.Type, q.Required)));
    }

    // --- Event log ---

    [Given(@"^a backup with event log entries (\d+) and (\d+) days old and retention of 90 days$")]
    public async Task EventLogBackup(int recent, int old)
    {
        await using (var db = await driver.DbAsync())
        {
            await db.EventLogEntries.ExecuteDeleteAsync();
        }

        foreach (var days in new[] { recent, old })
        {
            await driver.RecordEventAsync(driver.Day(-days, 12), new EventRecord(EventLevel.Information, EventCategory.System, EventTypes.System.DataCleanedUp,
                Details: new Dictionary<string, string> { [EventDetailKeys.Count] = days.ToString() }));
        }

        await data.CreateAsync([BackupSection.EventLog]);
        await using (var db = await driver.DbAsync())
        {
            await db.EventLogEntries.ExecuteDeleteAsync();
        }
    }

    [When(@"^the event log section is restored$")]
    public Task EventLogRestored() => RestoreAsync([BackupSection.EventLog]);

    [Then(@"^only the (\d+)-day-old entry is added$")]
    public async Task OnlyRecentAdded(int days)
    {
        Assert.Null(_problem);
        await using var db = await driver.DbAsync();
        var counts = (await db.EventLogEntries.Where(e => e.Type == EventTypes.System.DataCleanedUp).ToListAsync()).Select(e => e.Details[EventDetailKeys.Count]);
        Assert.Equal([days.ToString()], counts);
    }

    // --- Without passwords ---

    [Given(@"^a backup of users created without passwords and sign-in links$")]
    public async Task BackupWithoutPasswords()
    {
        if (!driver.HasUser("jdoe"))
        {
            await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        }

        await data.CreateAsync([BackupSection.Users], withoutSecrets: true);
    }

    [Given(@"^""(\w+)"" has a subscription link$")]
    public async Task HasSubscriptionLink(string userName)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        using var scope = driver.Server.Services.CreateScope();
        Assert.NotNull(await scope.ServiceProvider.GetRequiredService<Slotter.Calendar.CalendarFeedService>().CreateAsync(driver.User(userName).Id));
    }

    [Then(@"^""(\w+)"" exists and has no subscription link$")]
    public async Task ExistsWithoutSubscriptionLink(string userName)
    {
        Assert.Null(_problem);
        await using var db = await driver.DbAsync();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.UserName == userName);
        Assert.Null(user.CalendarFeedToken);
    }

    [When(@"^it is restored into an instance without ""(\w+)""$")]
    public async Task RestoredWithout(string userName)
    {
        await using (var db = await driver.DbAsync())
        {
            await db.Users.Where(u => u.UserName == userName).ExecuteDeleteAsync();
        }

        await RestoreAsync([BackupSection.Users]);
    }

    [Then(@"^""(\w+)"" exists and cannot sign in with a password until one is set$")]
    public async Task ExistsWithoutPassword(string userName)
    {
        Assert.Null(_problem);
        using var scope = driver.Server.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByNameAsync(userName);
        Assert.NotNull(user);
        Assert.False(await users.HasPasswordAsync(user));
        Assert.False(await users.CheckPasswordAsync(user, SlotterDriver.Password));
    }

    // --- Damaged and newer files ---

    private async Task ArrangeRestorableAsync()
    {
        await driver.CreateResourceAsync("Laser cutter");
        await data.CreateAsync();
        await data.SetInstancesAsync("Laser cutter", 3);
        _before = await data.SnapshotAsync();
    }

    [Given(@"^a backup file with a changed section$")]
    public async Task ChangedSection()
    {
        await ArrangeRestorableAsync();
        await data.RewriteAsync((name, text) => name.StartsWith("sections/resources", StringComparison.Ordinal) ? text.Replace("Laser cutter", "Laser cuttex") : text);
    }

    [When(@"^it is restored$")]
    public Task ItIsRestored() => RestoreAsync(data.Backup!.Sections, preferBackup: true);

    [Then(@"^the restore is rejected with ""([^""]+)"" and no data is changed$")]
    public async Task RejectedWith(string text)
    {
        ExpectRejected(text);
        await ExpectUnchangedAsync();
    }

    [When(@"^a backup with a newer format version is restored$")]
    public async Task NewerRestored()
    {
        await ArrangeRestorableAsync();
        await data.MakeNewerAsync();
        await ItIsRestored();
    }

    [Then(@"^the restore is rejected with a message naming its format version and the supported one$")]
    public async Task RejectedNewer()
    {
        Assert.Equal(BackupProblem.NewerFormat, _problem);
        var text = Text(_problem!.Value, _message);
        Assert.Contains($"version {BackupFormat.CurrentVersion + 1}", text);
        Assert.Contains($"version {BackupFormat.CurrentVersion} ", text);
        await ExpectUnchangedAsync();
    }

    // --- Creating and listing ---

    [When(@"^an authorized user creates a backup$")]
    public async Task AuthorizedCreates()
    {
        await driver.CreateUserAsync("authorized", [Permissions.ManageBackups], act: false);
        await data.CreateAsync(BackupCatalog.DefaultSections, actor: driver.Principal("authorized"));
    }

    [Then(@"^the backup is listed with kind ""one-time"" and its sections$")]
    public async Task ListedOneTime()
    {
        var backup = Assert.Single(await data.ListAsync());
        Assert.Equal(BackupKind.OneTime, backup.Kind);
        Assert.Equal(BackupCatalog.DefaultSections.Order(), backup.Sections.Order());
    }

    // --- Schedule ---

    [Given(@"^the schedule ""daily at 03:00""$")]
    public Task DailySchedule() => SaveScheduleAsync(Daily());

    [When(@"^it is 03:00$")]
    public Task ItIs3() => RunSchedulerAtAsync(driver.Day(1, 3));

    [Then(@"^a backup of kind ""scheduled"" is stored$")]
    public async Task ScheduledStored() => Assert.Single(await ScheduledAsync());

    [Given(@"^the schedule is off$")]
    public async Task ScheduleOff() => Assert.Equal(BackupFrequency.Off, (await ScheduleAsync()).Frequency);

    [When(@"^a day passes$")]
    public async Task DayPasses()
    {
        for (var hour = 1; hour <= 24; hour += 6)
        {
            await RunSchedulerAtAsync(driver.Day(0, 9).AddHours(hour));
        }
    }

    [Then(@"^no backup of kind ""scheduled"" is stored$")]
    public async Task NoScheduled() => Assert.Empty(await ScheduledAsync());

    [When(@"^an authorized user saves the schedule ""every (\d+) hours""$")]
    public async Task SavesEvery(int hours)
    {
        await SaveScheduleAsync(Daily());
        _before = BackupService.Summary(await ScheduleAsync());
        await SaveScheduleAsync(new BackupSchedule { Frequency = BackupFrequency.Hourly, IntervalHours = hours });
    }

    [Then(@"^the change is rejected with ""([^""]+)"" and the schedule is unchanged$")]
    public async Task ScheduleRejectedWith(string text)
    {
        ExpectRejected(text);
        Assert.Equal(_before, BackupService.Summary(await ScheduleAsync()));
    }

    [When(@"^""(\w+)"" saves the schedule ""daily at 03:00""$")]
    public async Task UserSavesDaily(string userName)
    {
        _before = BackupService.Summary(await ScheduleAsync());
        await SaveScheduleAsync(Daily(), userName);
    }

    [Then(@"^the change is rejected and the schedule is unchanged$")]
    public async Task ScheduleRejected()
    {
        Assert.Equal(BackupProblem.NotPermitted, _problem);
        Assert.Equal(_before, BackupService.Summary(await ScheduleAsync()));
    }

    // --- Retention ---

    [Given(@"^retention ""keep (\d+)"" and (\d+) scheduled backups$")]
    public async Task KeepAndBackups(int keep, int count)
    {
        await SaveScheduleAsync(Daily(keep));
        for (var day = 1; day <= count; day++)
        {
            await RunSchedulerAtAsync(driver.Day(day, 3));
        }

        _listBefore = await ScheduledAsync();
        Assert.Equal(count, _listBefore.Count);
    }

    [When(@"^a fourth scheduled backup is created$")]
    public Task FourthCreated() => RunSchedulerAtAsync(driver.Day(4, 3));

    [Then(@"^the oldest scheduled backup is deleted and (\d+) remain$")]
    public async Task OldestDeleted(int remain)
    {
        var now = await ScheduledAsync();
        Assert.Equal(remain, now.Count);
        Assert.DoesNotContain(now, b => b.FileName == _listBefore.MinBy(x => x.CreatedAt)!.FileName);
    }

    [Given(@"^retention ""delete after (\d+) days"" and the only backup is (\d+) days old$")]
    public async Task DeleteAfter(int days, int age)
    {
        await driver.Server.AtAsync(driver.Day(-age, 9), async () => await data.CreateAsync([BackupSection.Roles]));
        await SaveScheduleAsync(Daily(maxAge: days));
        Assert.Single(await data.ListAsync());
    }

    [When(@"^a scheduled backup fails$")]
    public async Task ScheduledFails()
    {
        // A directory where the backup file would be written makes the backup fail.
        var at = driver.Day(1, 3);
        System.IO.Directory.CreateDirectory(Path.Combine(Service.Directory, $"slotter-{at:yyyyMMdd-HHmmss}-scheduled.zip"));
        await RunSchedulerAtAsync(at);
        Assert.Empty(await ScheduledAsync());
    }

    [Then(@"^the (\d+)-day-old backup still exists$")]
    public async Task OldStillExists(int days) =>
        Assert.Equal(data.Backup!.FileName, Assert.Single(await data.ListAsync()).FileName);

    [Given(@"^the backup directory is not writable$")]
    public async Task DirectoryNotWritable()
    {
        await SaveScheduleAsync(Daily());
        if (System.IO.Directory.Exists(Service.Directory))
        {
            System.IO.Directory.Delete(Service.Directory, recursive: true);
        }

        // A file in place of the directory.
        await File.WriteAllTextAsync(Service.Directory, "");
    }

    [When(@"^a scheduled backup runs$")]
    public Task ScheduledRuns() => RunSchedulerAtAsync(driver.Day(1, 3));

    [Then(@"^the event log contains a failed backup with the reason$")]
    public async Task FailedLogged()
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.System.BackupFailed);
        Assert.Equal(EventLevel.Error, entry.Level);
        Assert.False(string.IsNullOrWhiteSpace(entry.Details[EventDetailKeys.Error]));
        File.Delete(Service.Directory);
    }

    // --- Deleting, downloading ---

    [When(@"^an authorized user deletes a stored backup$")]
    public async Task AuthorizedDeletes()
    {
        var backup = await data.CreateAsync([BackupSection.Roles]);
        var admin = await driver.AdministratorAsync();
        Assert.True((await data.WithAsync(s => s.DeleteAsync(admin, backup.FileName))).Succeeded);
    }

    [Then(@"^the backup is no longer listed and its file is gone$")]
    public async Task Gone()
    {
        Assert.Empty(await data.ListAsync());
        Assert.False(File.Exists(data.PathOf(data.Backup!)));
    }

    private async Task<BackupResult<Func<Stream, CancellationToken, Task>>> DownloadAsync(string? password, string? actor = null)
    {
        var principal = actor is null ? await driver.AdministratorAsync() : driver.Principal(actor);
        return await data.WithAsync(s => s.DownloadAsync(principal, data.Backup!.FileName, password));
    }

    [When(@"^a backup is downloaded encrypted with the password ""([^""]+)""$")]
    public async Task DownloadedWith(string password)
    {
        await data.CreateAsync([BackupSection.Roles]);
        Fail(await DownloadAsync(password));
    }

    [Then(@"^the download is rejected with ""([^""]+)""$")]
    public void DownloadRejected(string text) => ExpectRejected(text);

    [Given(@"^a backup downloaded encrypted with a password$")]
    public async Task DownloadedEncrypted()
    {
        await ArrangeRestorableAsync();
        var download = await DownloadAsync(Password);
        Assert.True(download.Succeeded);
        var file = new MemoryStream();
        await download.Value!(file, CancellationToken.None);
        _download = file.ToArray();
    }

    private byte[] _download = [];

    [When(@"^it is uploaded for a restore with another password$")]
    public async Task UploadedWithOther()
    {
        var admin = await driver.AdministratorAsync();
        var result = await data.WithAsync(s => s.UploadAsync(admin, new MemoryStream(_download), Password + "!"));
        if (!result.Succeeded)
        {
            Fail(result);
        }
    }

    [When(@"^an authorized user downloads a backup encrypted$")]
    public async Task AuthorizedDownloads()
    {
        await driver.CreateUserAsync("authorized", [Permissions.ManageBackups], act: false);
        await data.CreateAsync([BackupSection.Roles]);
        Assert.True((await DownloadAsync(Password, "authorized")).Succeeded);
    }

    [Then(@"^the event log contains a download of that backup by that user, marked as encrypted$")]
    public async Task DownloadLogged()
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.System.BackupDownloaded);
        Assert.Equal("authorized", entry.ActorName);
        Assert.Equal(data.Backup!.FileName, entry.Details[EventDetailKeys.Backup]);
        Assert.Equal("Encrypted", entry.Details[EventDetailKeys.Encryption]);
    }

    // --- Restore ---

    [Given(@"^a backup with all sections$")]
    public async Task AllSections()
    {
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.CreateResourceAsync("Laser cutter");
        await driver.BookAsync("jdoe", "Laser cutter", driver.Day(1, 13), driver.Day(1, 14));
        _ids.Add(await driver.CreateBlockedTimeAsync(["Laser cutter"], driver.Day(2, 8), driver.Day(2, 12), "Maintenance"));
        await data.CreateAsync();
        // Changes after the backup: blocked time gone, a user renamed, another booking.
        await using var db = await driver.DbAsync();
        await db.BlockedTimes.ExecuteDeleteAsync();
        await db.Users.Where(u => u.UserName == "jdoe").ExecuteUpdateAsync(u => u.SetProperty(x => x.FirstName, "Changed"));
        await driver.BookAsync("jdoe", "Laser cutter", driver.Day(8, 13), driver.Day(8, 14));
    }

    [When(@"^only the section blocks is restored$")]
    public Task OnlyBlockedTimes() => RestoreAsync([BackupSection.BlockedTimes]);

    [Then(@"^blocks, resources and roles are restored and users and bookings are unchanged$")]
    public async Task PartRestored()
    {
        Assert.Null(_problem);
        await using var db = await driver.DbAsync();
        Assert.Equal(1, await db.BlockedTimes.CountAsync());
        Assert.True(await db.Set<Resource>().AnyAsync(r => r.Name == "Laser cutter"));
        Assert.Equal("Changed", await db.Users.Where(u => u.UserName == "jdoe").Select(u => u.FirstName).SingleAsync());
        Assert.Equal(2, await db.Bookings.CountAsync());
    }

    [Given(@"^a backup of another instance with (\d+) bookings$")]
    public async Task OtherInstanceBookings(int count)
    {
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.CreateResourceAsync("Laser cutter");
        for (var i = 0; i < count; i++)
        {
            await driver.BookAsync("jdoe", "Laser cutter", driver.Day(7 * i + 1, 13), driver.Day(7 * i + 1, 14));
        }

        await data.CreateAsync([BackupSection.Bookings]);
        await data.FromOtherInstanceAsync();
        await using var db = await driver.DbAsync();
        await db.Bookings.ExecuteDeleteAsync();
        _count = await db.Bookings.CountAsync();
    }

    [When(@"^its bookings section is restored twice with ""prefer system""$")]
    public async Task BookingsTwice()
    {
        await RestoreAsync([BackupSection.Bookings]);
        await RestoreAsync([BackupSection.Bookings]);
    }

    [Then(@"^the instance has exactly (\d+) more bookings$")]
    public async Task MoreBookings(int more)
    {
        Assert.Null(_problem);
        await using var db = await driver.DbAsync();
        Assert.Equal(_count + more, await db.Bookings.CountAsync());
    }

    [Given(@"^a backup of another instance with user ""([^""]+)"" and this instance has an account with ""([^""]+)""$")]
    public async Task OtherInstanceUser(string email, string localEmail)
    {
        var user = await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await data.CreateAsync([BackupSection.Users]);
        await data.FromOtherInstanceAsync();
        await using var db = await driver.DbAsync();
        await db.Users.Where(u => u.Id == user.Id).ExecuteDeleteAsync();
        await driver.CreateUserAsync("john", [Permissions.BookResources], act: false);
        await driver.UpdateUserAsync("john", u => u.Email = localEmail);
        Assert.Equal(email, user.Email);
    }

    [When(@"^the users section is restored$")]
    public Task UsersRestored() => RestoreAsync([BackupSection.Users]);

    [Then(@"^no second account is created$")]
    public async Task NoSecondAccount()
    {
        Assert.Null(_problem);
        await using var db = await driver.DbAsync();
        Assert.Equal(1, await db.Users.CountAsync(u => u.NormalizedEmail == "JDOE@EXAMPLE.ORG"));
        Assert.False(await db.Users.AnyAsync(u => u.UserName == "jdoe"));
    }

    [Given(@"^a backup in which ""Laser cutter"" has (\d+) instances and the system has (\d+)$")]
    public Task InstancesDiffer(int backup, int system) => data.InstancesDifferAsync();

    [When(@"^the resources section is previewed$")]
    public async Task ResourcesPreviewed() => _preview = await data.PreviewAsync([BackupSection.Resources]);

    [Then(@"^""([^""]+)"" is listed as conflicting with the field instances and still has (\d+) instances$")]
    public async Task ListedConflicting(string resource, int instances)
    {
        var section = _preview!.Previews.Single(p => p.Section == BackupSection.Resources);
        var conflict = Assert.Single(section.Conflicts);
        Assert.Equal(resource, conflict.Label);
        var change = Assert.Single(conflict.Changes, c => c.Field == nameof(Resource.Instances));
        Assert.Equal(("2", "3"), (change.Backup, change.System));
        Assert.Equal(instances, await data.InstancesAsync(resource));
    }

    [When(@"^the resources section is restored with ""prefer backup""$")]
    public Task ResourcesPreferBackup() => RestoreAsync([BackupSection.Resources], preferBackup: true);

    [Then(@"^""([^""]+)"" has (\d+) instances$")]
    public async Task HasInstances(string resource, int instances)
    {
        Assert.Null(_problem);
        Assert.Equal(instances, await data.InstancesAsync(resource));
    }

    [Given(@"^a backup with ""Laser cutter"" and its (\d+) bookings, and ""Laser cutter"" was deleted since$")]
    public async Task DeletedSince(int count)
    {
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        var laser = await driver.CreateResourceAsync("Laser cutter");
        await driver.CreateResourceAsync("Prusa MK4");
        for (var i = 0; i < count; i++)
        {
            await driver.BookAsync("jdoe", "Laser cutter", driver.Day(7 * i + 1, 13), driver.Day(7 * i + 1, 14));
        }

        await data.CreateAsync([BackupSection.Resources, BackupSection.Bookings]);
        var admin = await driver.AdministratorAsync();
        Assert.True((await driver.WithAsync<ResourceService, ResourceResult>(s => s.DeleteAsync(admin, laser))).Succeeded);
        _before = await data.SnapshotAsync();
    }

    [When(@"^the sections resources and bookings are restored with ""prefer system""$")]
    public Task ResourcesAndBookings() => RestoreAsync([BackupSection.Resources, BackupSection.Bookings]);

    [Then(@"^""Laser cutter"" exists again with its (\d+) bookings and other resources are unchanged$")]
    public async Task ExistsAgain(int count)
    {
        Assert.Null(_problem);
        await using var db = await driver.DbAsync();
        var laser = await db.Set<Resource>().SingleAsync(r => r.Name == "Laser cutter");
        Assert.Equal(count, await db.Bookings.CountAsync(b => b.ResourceId == laser.Id));
        Assert.Equal(1, await db.Set<Resource>().CountAsync(r => r.Name == "Prusa MK4"));
    }

    [Given(@"^the system has a block that is not in the backup$")]
    public async Task BlockedNotInBackup()
    {
        await driver.CreateResourceAsync("Laser cutter");
        await data.CreateAsync([BackupSection.BlockedTimes]);
        _ids.Add(await driver.CreateBlockedTimeAsync(["Laser cutter"], driver.Day(2, 8), driver.Day(2, 12), "Maintenance"));
    }

    [When(@"^the blocks section is restored with ""delete""$")]
    public Task BlockedDelete() => RestoreAsync([BackupSection.BlockedTimes], delete: true);

    [Then(@"^that block no longer exists$")]
    public async Task BlockedGone()
    {
        Assert.Null(_problem);
        await using var db = await driver.DbAsync();
        Assert.False(await db.BlockedTimes.AnyAsync(b => b.Id == _ids[0]));
    }

    [When(@"^a restore runs$")]
    public async Task ARestoreRuns()
    {
        await data.CreateAsync([BackupSection.Roles]);
        await RestoreAsync([BackupSection.Roles]);
    }

    [Then(@"^a backup of kind ""before restore"" is listed with a time before the restore$")]
    public async Task SafetyListed()
    {
        Assert.Null(_problem);
        var safety = Assert.Single(await data.ListAsync(), b => b.Kind == BackupKind.BeforeRestore);
        var restored = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.System.BackupRestored);
        Assert.True(safety.CreatedAt <= restored.OccurredAt);
        Assert.Equal(Enum.GetValues<BackupSection>(), safety.Sections.Order());
    }

    [Given(@"^a restore is running$")]
    public async Task RestoreRunning()
    {
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.CreateResourceAsync("Laser cutter");
        await data.HoldRestoreLockAsync();
    }

    [When(@"^""(\w+)"" books ""([^""]+)""$")]
    public async Task Books(string userName, string resource)
    {
        try
        {
            await driver.BookAsync(userName, resource, driver.Day(1, 13), driver.Day(1, 14));
        }
        catch (MaintenanceException e)
        {
            _message = e.Message;
        }
    }

    [Then(@"^the booking is rejected with ""([^""]+)""$")]
    public void BookingRejected(string text) => Assert.Equal(text, _message);

    [Given(@"^a backup from before the restoring user's account was created$")]
    public async Task BackupBeforeAccount()
    {
        await data.CreateAsync([BackupSection.Users]);
        await driver.CreateUserAsync("restorer", [Permissions.RestoreBackups], act: false);
        _before = await data.SnapshotAsync();
    }

    [When(@"^the users section is restored with ""delete""$")]
    public async Task UsersDelete()
    {
        var result = await data.RestoreAsync([BackupSection.Users], delete: true, actor: driver.Principal("restorer"));
        Assert.False(result.Succeeded);
        Fail(result);
    }

    [Then(@"^the restore is rejected with a message that the own account would be removed$")]
    public async Task OwnAccountRejected()
    {
        Assert.Equal(BackupProblem.OwnAccountRemoved, _problem);
        Assert.Equal(_before, await data.SnapshotAsync());
    }
}
