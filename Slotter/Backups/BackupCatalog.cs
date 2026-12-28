namespace Slotter.Backups;

/// <summary>Data areas a backup can hold. Names are stable: they appear in backup files.</summary>
public enum BackupSection
{
    Roles,
    Users,
    Resources,
    Budgets,
    BlockedTimes,
    Quizzes,
    Events,
    Bookings,
    Wallets,
    Announcements,
    EmailTemplates,
    Wiki,
    Projects,
    EventLog,
}

/// <param name="Name">Table name.</param>
/// <param name="Filter">SQL condition on the table's rows (alias <c>t</c>) when a table is split between sections.</param>
/// <param name="Secret">Left out of backups without secrets.</param>
public sealed record BackupTable(string Name, string? Filter = null, bool Secret = false);

/// <summary>Which tables belong to which section and what each section depends on.</summary>
public static class BackupCatalog
{
    /// <summary>Columns left out of backups without secrets (all tables).</summary>
    public static readonly IReadOnlySet<string> SecretColumns = new HashSet<string> { "PasswordHash", "CalendarFeedToken" };

    /// <summary>Columns that change without a user's edit; they are restored but not compared.</summary>
    public static readonly IReadOnlySet<string> VolatileColumns = new HashSet<string> { "ConcurrencyStamp", "LastActivityAt", "AccessFailedCount" };

    /// <summary>Tables that are not data of the installation and never part of a backup.</summary>
    public static readonly IReadOnlySet<string> ExcludedTables = new HashSet<string>
    {
        "InstanceSettings", "BackupSchedules", "BackupOrigins", "BackupRuns",
    };

    public static readonly IReadOnlyDictionary<BackupSection, IReadOnlyList<BackupTable>> Tables = new Dictionary<BackupSection, IReadOnlyList<BackupTable>>
    {
        [BackupSection.Roles] = [new("AspNetRoles"), new("AspNetRoleClaims")],
        [BackupSection.Users] =
        [
            new("AspNetUsers"), new("AspNetUserRoles"), new("AspNetUserClaims"), new("UserAttributeValues"),
            new("AspNetUserLogins", Secret: true), new("AspNetUserTokens", Secret: true),
        ],
        [BackupSection.Resources] =
        [
            new("OpeningHoursSchedules"), new("OpeningHoursWeeklyWindows"), new("OpeningHoursExceptions"), new("OpeningHoursExceptionWindows"),
            new("ResourceGroups"), new("ResourceGroupRoles"), new("ResourceGroupRoleSchedules"), new("ResourceOptions"), new("ResourceOptionValues"), new("ResourceOptionValueRoles"),
            new("Resources"), new("ResourceRoles"), new("ResourceRoleSchedules"), new("ResourceOptionAssignments"), new("BookingFields"),
            new("BookingFieldAssignments"),
        ],
        [BackupSection.Budgets] = [new("Budgets"), new("BudgetMembers"), new("BudgetChanges")],
        [BackupSection.BlockedTimes] = [new("BlockedTimes"), new("BlockedTimeResources")],
        [BackupSection.Quizzes] = [new("QuestionPools"), new("QuizQuestions"), new("Quizzes"), new("QuizPools"), new("QuizAttempts")],
        [BackupSection.Events] =
        [
            new("Events"), new("EventResources"), new("EventChanges"), new("EventRegistrationRoles"), new("EventCompletionRoles"), new("EventQuestions"),
            new("EventRegistrations"), new("Payments", Filter: "t.\"EventRegistrationId\" IS NOT NULL"),
            new("EventTemplates"), new("EventTemplateResources"), new("EventTemplateRegistrationRoles"), new("EventTemplateCompletionRoles"),
            new("EventTemplateQuestions"),
        ],
        [BackupSection.Bookings] =
        [
            new("Bookings"), new("BookingValues"), new("BookingChanges"), new("BookingAttributeValues"), new("BookingFieldValues"),
            new("Payments", Filter: "t.\"BookingId\" IS NOT NULL"),
        ],
        [BackupSection.Wallets] = [new("WalletTransactions")],
        [BackupSection.Announcements] = [new("Announcements"), new("AnnouncementRoles")],
        [BackupSection.EmailTemplates] = [new("EmailTemplates")],
        [BackupSection.Wiki] = [new("WikiPages"), new("WikiPageRoles"), new("WikiPageVersions")],
        [BackupSection.Projects] = [new("Projects"), new("ProjectItems"), new("ProjectMembers"), new("ProjectVersions")],
        [BackupSection.EventLog] = [new("EventLogEntries")],
    };

    public static readonly IReadOnlyDictionary<BackupSection, IReadOnlyList<BackupSection>> Dependencies = new Dictionary<BackupSection, IReadOnlyList<BackupSection>>
    {
        [BackupSection.Roles] = [],
        [BackupSection.Users] = [BackupSection.Roles],
        [BackupSection.Resources] = [BackupSection.Roles],
        [BackupSection.Budgets] = [BackupSection.Users],
        [BackupSection.BlockedTimes] = [BackupSection.Resources],
        [BackupSection.Quizzes] = [BackupSection.Users],
        [BackupSection.Events] = [BackupSection.Users, BackupSection.Resources, BackupSection.Budgets, BackupSection.Quizzes],
        [BackupSection.Bookings] = [BackupSection.Users, BackupSection.Resources, BackupSection.Budgets],
        [BackupSection.Wallets] = [BackupSection.Users, BackupSection.Events, BackupSection.Bookings],
        [BackupSection.Announcements] = [BackupSection.Roles],
        [BackupSection.EmailTemplates] = [],
        [BackupSection.Wiki] = [BackupSection.Roles, BackupSection.Users, BackupSection.Resources],
        [BackupSection.Projects] = [BackupSection.Users],
        [BackupSection.EventLog] = [],
    };

    /// <summary>Sections selected by default: all but the event log.</summary>
    public static readonly IReadOnlyList<BackupSection> DefaultSections = Enum.GetValues<BackupSection>().Where(s => s != BackupSection.EventLog).ToList();

    /// <summary>The selected sections with every section they depend on, in <see cref="BackupSection"/> order.</summary>
    public static IReadOnlyList<BackupSection> WithDependencies(IEnumerable<BackupSection> selected)
    {
        var result = new HashSet<BackupSection>();
        var pending = new Stack<BackupSection>(selected);
        while (pending.TryPop(out var section))
        {
            if (result.Add(section))
            {
                foreach (var dependency in Dependencies[section])
                {
                    pending.Push(dependency);
                }
            }
        }

        return result.Order().ToList();
    }

    /// <summary>For each section added only as a dependency: the selected sections that need it.</summary>
    public static IReadOnlyDictionary<BackupSection, IReadOnlyList<BackupSection>> RequiredBy(IReadOnlyCollection<BackupSection> selected) =>
        WithDependencies(selected)
            .Where(s => !selected.Contains(s))
            .ToDictionary(s => s, s => (IReadOnlyList<BackupSection>)selected.Where(x => WithDependencies([x]).Contains(s)).Order().ToList());
}
