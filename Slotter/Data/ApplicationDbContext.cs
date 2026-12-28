using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.OpeningHours;
using Slotter.Users;

namespace Slotter.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
        // Every SaveChanges runs in a transaction and so takes the WriteLock, also for a single command.
        Database.AutoTransactionBehavior = AutoTransactionBehavior.Always;
    }

    /// <summary>Set while migrating, exporting backups and recording events: transactions then do not take the <see cref="WriteLock"/> (see there).</summary>
    internal bool SkipWriteLock { get; set; }

    /// <summary>Set for the context of a running restore and for event log entries: their transactions pass the maintenance check of <see cref="WriteLock"/>.</summary>
    internal bool IgnoreMaintenance { get; set; }

    public DbSet<OpeningHoursSchedule> OpeningHoursSchedules => Set<OpeningHoursSchedule>();

    public DbSet<EventLogEntry> EventLogEntries => Set<EventLogEntry>();

    public DbSet<Resource> Resources => Set<Resource>();

    public DbSet<ResourceRole> ResourceRoles => Set<ResourceRole>();

    public DbSet<ResourceGroup> ResourceGroups => Set<ResourceGroup>();

    public DbSet<ResourceOption> ResourceOptions => Set<ResourceOption>();

    public DbSet<ResourceOptionValue> ResourceOptionValues => Set<ResourceOptionValue>();

    public DbSet<ResourceOptionValueRole> ResourceOptionValueRoles => Set<ResourceOptionValueRole>();

    public DbSet<ResourceOptionAssignment> ResourceOptionAssignments => Set<ResourceOptionAssignment>();

    public DbSet<ResourceRoleSchedule> ResourceRoleSchedules => Set<ResourceRoleSchedule>();

    public DbSet<UserAttributeValue> UserAttributeValues => Set<UserAttributeValue>();

    public DbSet<Booking> Bookings => Set<Booking>();

    public DbSet<BookingChange> BookingChanges => Set<BookingChange>();

    public DbSet<BookingAttributeValue> BookingAttributeValues => Set<BookingAttributeValue>();

    public DbSet<BookingField> BookingFields => Set<BookingField>();

    public DbSet<BookingFieldAssignment> BookingFieldAssignments => Set<BookingFieldAssignment>();

    public DbSet<BookingFieldValue> BookingFieldValues => Set<BookingFieldValue>();

    public DbSet<BlockedTime> BlockedTimes => Set<BlockedTime>();

    public DbSet<BlockedTimeResource> BlockedTimeResources => Set<BlockedTimeResource>();

    public DbSet<Event> Events => Set<Event>();

    public DbSet<EventResource> EventResources => Set<EventResource>();

    public DbSet<EventChange> EventChanges => Set<EventChange>();

    public DbSet<EventRegistrationRole> EventRegistrationRoles => Set<EventRegistrationRole>();

    public DbSet<EventCompletionRole> EventCompletionRoles => Set<EventCompletionRole>();

    public DbSet<EventQuestion> EventQuestions => Set<EventQuestion>();

    public DbSet<EventRegistration> EventRegistrations => Set<EventRegistration>();

    public DbSet<EventTemplate> EventTemplates => Set<EventTemplate>();

    public DbSet<EventTemplateResource> EventTemplateResources => Set<EventTemplateResource>();

    public DbSet<EventTemplateRegistrationRole> EventTemplateRegistrationRoles => Set<EventTemplateRegistrationRole>();

    public DbSet<EventTemplateCompletionRole> EventTemplateCompletionRoles => Set<EventTemplateCompletionRole>();

    public DbSet<EventTemplateQuestion> EventTemplateQuestions => Set<EventTemplateQuestion>();

    public DbSet<Slotter.Announcements.Announcement> Announcements => Set<Slotter.Announcements.Announcement>();

    public DbSet<Slotter.Wiki.WikiPage> WikiPages => Set<Slotter.Wiki.WikiPage>();

    public DbSet<Slotter.Wiki.WikiPageVersion> WikiPageVersions => Set<Slotter.Wiki.WikiPageVersion>();

    public DbSet<Slotter.Projects.Project> Projects => Set<Slotter.Projects.Project>();

    public DbSet<Slotter.Projects.ProjectMember> ProjectMembers => Set<Slotter.Projects.ProjectMember>();

    public DbSet<Slotter.Projects.ProjectVersion> ProjectVersions => Set<Slotter.Projects.ProjectVersion>();

    public DbSet<Slotter.Quizzes.QuestionPool> QuestionPools => Set<Slotter.Quizzes.QuestionPool>();

    public DbSet<Slotter.Quizzes.QuizQuestion> QuizQuestions => Set<Slotter.Quizzes.QuizQuestion>();

    public DbSet<Slotter.Quizzes.Quiz> Quizzes => Set<Slotter.Quizzes.Quiz>();

    public DbSet<Slotter.Quizzes.QuizPool> QuizPools => Set<Slotter.Quizzes.QuizPool>();

    public DbSet<Slotter.Quizzes.QuizAttempt> QuizAttempts => Set<Slotter.Quizzes.QuizAttempt>();

    public DbSet<Slotter.Payments.Payment> Payments => Set<Slotter.Payments.Payment>();

    public DbSet<Slotter.Email.EmailTemplate> EmailTemplates => Set<Slotter.Email.EmailTemplate>();

    public DbSet<Slotter.Budgets.Budget> Budgets => Set<Slotter.Budgets.Budget>();

    public DbSet<Slotter.Budgets.BudgetMember> BudgetMembers => Set<Slotter.Budgets.BudgetMember>();

    public DbSet<Slotter.Budgets.BudgetChange> BudgetChanges => Set<Slotter.Budgets.BudgetChange>();

    public DbSet<Slotter.Wallets.WalletTransaction> WalletTransactions => Set<Slotter.Wallets.WalletTransaction>();

    /// <summary>
    /// <see cref="DateTime"/> values are local wall-clock or UTC times without offset (see each property).
    /// They are stored as <c>timestamp without time zone</c> and read back with kind Unspecified.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveColumnType("timestamp without time zone").HaveConversion<UnspecifiedDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<IdentityRole>().HasData(Authorization.BuiltInRoles.All.Select(r => new IdentityRole
        {
            Id = r.Id,
            Name = r.Name,
            NormalizedName = r.NormalizedName,
            ConcurrencyStamp = r.Id,
        }));

        builder.Entity<ApplicationUser>()
            .Property(u => u.LoginMethod)
            .HasConversion<string>()
            .HasMaxLength(16);

        // An email belongs to at most one account (see UniqueEmailValidator); accounts without email are allowed (NULLs are distinct).
        builder.Entity<ApplicationUser>()
            .HasIndex(u => u.NormalizedEmail)
            .HasDatabaseName("EmailIndex")
            .IsUnique();

        builder.Entity<ApplicationUser>()
            .HasIndex(u => u.CalendarFeedToken)
            .IsUnique();

        ConfigureOpeningHours(builder);
        ConfigureEventLog(builder);
        ConfigureResources(builder);
        ConfigureUserAttributes(builder);
        ConfigureBookings(builder);
        ConfigureBlockedTimes(builder);
        ConfigureEvents(builder);
        ConfigureEventTemplates(builder);
        ConfigurePayments(builder);
        ConfigureBudgets(builder);
        ConfigureWallets(builder);
        ConfigureBackups(builder);
        ConfigureTranslations(builder);
    }

    private static void ConfigureBackups(ModelBuilder builder)
    {
        builder.Entity<Backups.InstanceSettings>(e =>
        {
            e.ToTable("InstanceSettings");
            e.Property(s => s.Id).ValueGeneratedNever();
        });
        builder.Entity<Backups.BackupSchedule>(e =>
        {
            e.ToTable("BackupSchedules");
            e.Property(s => s.Id).ValueGeneratedNever();
            e.Property(s => s.Frequency).HasConversion<string>().HasMaxLength(16);
            e.Property(s => s.Weekday).HasConversion<string>().HasMaxLength(16);
            // Section names, comma-separated: stable when sections are added.
            e.Property(s => s.Sections).HasConversion(
                    v => string.Join(",", v),
                    v => v.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<Backups.BackupSection>).ToList(),
                    JsonListComparer<Backups.BackupSection>())
                .HasMaxLength(256)
                .IsRequired();
            e.HasData(new Backups.BackupSchedule { Id = Backups.BackupSchedule.SingletonId, Sections = [.. Backups.BackupCatalog.DefaultSections] });
        });
        builder.Entity<Backups.BackupOrigin>(e =>
        {
            e.ToTable("BackupOrigins");
            e.Property(o => o.Table).HasMaxLength(64);
            e.Property(o => o.SourceKey).HasMaxLength(256);
            e.Property(o => o.LocalKey).HasMaxLength(256);
            e.HasIndex(o => new { o.SourceInstanceId, o.Table, o.SourceKey }).IsUnique();
        });
        builder.Entity<Backups.BackupRun>(e =>
        {
            e.ToTable("BackupRuns");
            e.HasKey(r => r.ScheduledFor);
        });
    }

    /// <summary>Templates never block deletions: resources and roles leave them, a deleted responsible user becomes empty.</summary>
    private static void ConfigureEventTemplates(ModelBuilder builder)
    {
        builder.Entity<EventTemplate>(e =>
        {
            e.ToTable("EventTemplates");
            e.Property(v => v.Name).HasMaxLength(Event.NameMaxLength).IsRequired();
            e.Property(v => v.Description).HasMaxLength(Event.DescriptionMaxLength);
            e.Property(v => v.Fee).HasPrecision(9, 2);
            e.Property(v => v.RegistrationAccess).HasConversion<string>().HasMaxLength(16);
            e.Property(v => v.MinimumLeadUnit).HasConversion<string>().HasMaxLength(16);
            e.HasMany(v => v.Resources).WithOne().HasForeignKey(r => r.TemplateId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(v => v.RegistrationRoles).WithOne().HasForeignKey(r => r.TemplateId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(v => v.CompletionRoles).WithOne().HasForeignKey(r => r.TemplateId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(v => v.Questions).WithOne().HasForeignKey(q => q.TemplateId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Slotter.Quizzes.Quiz>().WithMany().HasForeignKey(v => v.RequiredQuizId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<EventTemplateResource>(e =>
        {
            e.ToTable("EventTemplateResources");
            e.HasKey(r => new { r.TemplateId, r.ResourceId, r.Mode });
            e.Property(r => r.Mode).HasConversion<string>().HasMaxLength(16);
            e.HasOne(r => r.Resource).WithMany().HasForeignKey(r => r.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(r => r.ResourceId);
        });

        builder.Entity<EventTemplateRegistrationRole>(e =>
        {
            e.ToTable("EventTemplateRegistrationRoles");
            e.HasKey(r => new { r.TemplateId, r.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<EventTemplateCompletionRole>(e =>
        {
            e.ToTable("EventTemplateCompletionRoles");
            e.HasKey(r => new { r.TemplateId, r.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<EventTemplateQuestion>(e =>
        {
            e.ToTable("EventTemplateQuestions");
            e.Property(q => q.Label).HasMaxLength(EventQuestion.LabelMaxLength).IsRequired();
            e.Property(q => q.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(q => q.Url).HasMaxLength(EventQuestion.UrlMaxLength);
            e.Property(q => q.Choices).HasConversion(JsonListConverter<string>(), JsonListComparer<string>()).IsRequired();
            e.HasIndex(q => new { q.TemplateId, q.Position });
        });
    }

    private static void ConfigureEvents(ModelBuilder builder)
    {
        builder.Entity<Event>(e =>
        {
            e.ToTable("Events");
            e.Property(v => v.Name).HasMaxLength(Event.NameMaxLength).IsRequired();
            e.Property(v => v.Description).HasMaxLength(Event.DescriptionMaxLength);
            e.Property(v => v.CancellationReason).HasMaxLength(Event.CancellationReasonMaxLength);
            e.Property(v => v.Fee).HasPrecision(9, 2);
            e.Property(v => v.Status).HasConversion<string>().HasMaxLength(16);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.ResponsibleUserId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.CreatedById).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.CancelledById).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(v => v.Resources).WithOne().HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(v => new { v.Start, v.End });
        });

        builder.Entity<EventResource>(e =>
        {
            e.ToTable("EventResources");
            e.HasKey(r => new { r.EventId, r.ResourceId, r.Mode });
            e.Property(r => r.Mode).HasConversion<string>().HasMaxLength(16);
            e.HasOne(r => r.Resource).WithMany().HasForeignKey(r => r.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(r => r.ResourceId);
        });

        builder.Entity<EventChange>(e =>
        {
            e.ToTable("EventChanges");
            e.HasOne<Event>().WithMany().HasForeignKey(c => c.EventId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.ActorId).OnDelete(DeleteBehavior.SetNull);
            e.Property(c => c.Kind).HasConversion<string>().HasMaxLength(16);
            e.Property(c => c.Fields).HasConversion(JsonListConverter<EventFieldChange>(), JsonListComparer<EventFieldChange>()).HasColumnType("jsonb").IsRequired();
            e.HasIndex(c => c.EventId);
        });

        // Blocked times of an event go with it; its bookings stay as usage records without the link.
        builder.Entity<Event>(e =>
        {
            e.Property(v => v.RegistrationAccess).HasConversion<string>().HasMaxLength(16);
            e.Property(v => v.MinimumLeadUnit).HasConversion<string>().HasMaxLength(16);
            e.HasMany(v => v.CompletionRoles).WithOne().HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(v => v.RegistrationRoles).WithOne().HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(v => v.Questions).WithOne().HasForeignKey(q => q.EventId).OnDelete(DeleteBehavior.Cascade);
            // Deleting a quiz is rejected while an upcoming event requires it; ended events lose the requirement.
            e.HasOne<Slotter.Quizzes.Quiz>().WithMany().HasForeignKey(v => v.RequiredQuizId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<EventRegistrationRole>(e =>
        {
            e.ToTable("EventRegistrationRoles");
            e.HasKey(r => new { r.EventId, r.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        // Deleting a role used by an event that has not ended is rejected (RoleService); ended events lose it.
        builder.Entity<EventCompletionRole>(e =>
        {
            e.ToTable("EventCompletionRoles");
            e.HasKey(r => new { r.EventId, r.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Slotter.Announcements.Announcement>(e =>
        {
            e.ToTable("Announcements");
            e.Property(a => a.Title).HasMaxLength(Slotter.Announcements.Announcement.TitleMaxLength).IsRequired();
            e.Property(a => a.Text).HasMaxLength(Slotter.Announcements.Announcement.TextMaxLength).IsRequired();
            e.Property(a => a.Audience).HasConversion<string>().HasMaxLength(16);
            e.HasMany(a => a.Roles).WithOne().HasForeignKey(r => r.AnnouncementId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Slotter.Wiki.WikiPage>(e =>
        {
            e.ToTable("WikiPages");
            e.Property(p => p.Title).HasMaxLength(Slotter.Wiki.WikiPage.TitleMaxLength).IsRequired();
            e.Property(p => p.NormalizedTitle).HasMaxLength(Slotter.Wiki.WikiPage.TitleMaxLength).IsRequired();
            e.Property(p => p.Address).HasMaxLength(Slotter.Wiki.WikiPage.AddressMaxLength).IsRequired();
            e.Property(p => p.Content).IsRequired();
            e.Property(p => p.PlainText).IsRequired();
            e.Property(p => p.Audience).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(p => p.NormalizedTitle).IsUnique();
            e.HasIndex(p => p.Address).IsUnique();
            // A page with child pages cannot be deleted (WikiService); Restrict keeps the tree intact otherwise.
            e.HasOne<Slotter.Wiki.WikiPage>().WithMany().HasForeignKey(p => p.ParentId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(p => p.Roles).WithOne().HasForeignKey(r => r.PageId).OnDelete(DeleteBehavior.Cascade);
            // Pages of a deleted resource become top-level pages.
            e.HasOne<Resource>().WithMany().HasForeignKey(p => p.ResourceId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany<Slotter.Wiki.WikiPageVersion>().WithOne().HasForeignKey(v => v.PageId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Slotter.Wiki.WikiPageRole>(e =>
        {
            e.ToTable("WikiPageRoles");
            e.HasKey(r => new { r.PageId, r.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Slotter.Wiki.WikiPageVersion>(e =>
        {
            e.ToTable("WikiPageVersions");
            e.Property(v => v.Title).HasMaxLength(Slotter.Wiki.WikiPage.TitleMaxLength).IsRequired();
            e.Property(v => v.Content).IsRequired();
            e.HasIndex(v => new { v.PageId, v.Number }).IsUnique();
            // The version stays when the account is deleted and shows "deleted user".
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.AuthorId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Slotter.Projects.Project>(e =>
        {
            e.ToTable("Projects");
            e.Property(p => p.Title).HasMaxLength(Slotter.Projects.Project.TitleMaxLength).IsRequired();
            e.Property(p => p.Content).IsRequired();
            e.Property(p => p.PlainText).IsRequired();
            e.Property(p => p.Visibility).HasConversion<string>().HasMaxLength(16);
            // Rebuilds stay when their original is deleted and lose the link.
            e.HasOne<Slotter.Projects.Project>().WithMany().HasForeignKey(p => p.OriginalId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(p => p.Items).WithOne().HasForeignKey(i => i.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(p => p.Members).WithOne().HasForeignKey(m => m.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany<Slotter.Projects.ProjectVersion>().WithOne().HasForeignKey(v => v.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(p => p.UpdatedAt);
        });

        builder.Entity<Slotter.Projects.ProjectItem>(e =>
        {
            e.ToTable("ProjectItems");
            e.Property(i => i.Name).HasMaxLength(Slotter.Projects.ProjectItem.NameMaxLength).IsRequired();
            e.Property(i => i.Description).HasMaxLength(Slotter.Projects.ProjectItem.DescriptionMaxLength);
            e.Property(i => i.Url).HasMaxLength(Slotter.Projects.ProjectItem.UrlMaxLength);
            e.HasIndex(i => new { i.ProjectId, i.Position });
        });

        builder.Entity<Slotter.Projects.ProjectMember>(e =>
        {
            e.ToTable("ProjectMembers");
            e.HasKey(m => new { m.ProjectId, m.UserId });
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Slotter.Quizzes.QuestionPool>(e =>
        {
            e.ToTable("QuestionPools");
            e.Property(p => p.Name).HasMaxLength(Slotter.Quizzes.QuestionPool.NameMaxLength).IsRequired();
            e.HasIndex(p => p.Name).IsUnique();
            e.HasMany(p => p.Questions).WithOne().HasForeignKey(q => q.PoolId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Slotter.Quizzes.QuizQuestion>(e =>
        {
            e.ToTable("QuizQuestions");
            e.Property(q => q.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(q => q.Text).HasMaxLength(Slotter.Quizzes.QuizQuestion.TextMaxLength).IsRequired();
            e.Property(q => q.Parts).HasConversion(JsonListConverter<Slotter.Quizzes.QuizQuestionPart>(),
                JsonListComparer<Slotter.Quizzes.QuizQuestionPart>()).HasColumnType("jsonb").IsRequired();
            e.Property(q => q.Choices).HasConversion(JsonListConverter<string>(), JsonListComparer<string>()).HasColumnType("jsonb").IsRequired();
        });

        builder.Entity<Slotter.Quizzes.Quiz>(e =>
        {
            e.ToTable("Quizzes");
            e.Property(q => q.Name).HasMaxLength(Slotter.Quizzes.Quiz.NameMaxLength).IsRequired();
            e.Property(q => q.Description).HasMaxLength(Slotter.Quizzes.Quiz.DescriptionMaxLength);
            e.HasIndex(q => q.Name).IsUnique();
            e.HasMany(q => q.Pools).WithOne().HasForeignKey(p => p.QuizId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany<Slotter.Quizzes.QuizAttempt>().WithOne().HasForeignKey(a => a.QuizId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Slotter.Quizzes.QuizPool>(e =>
        {
            e.ToTable("QuizPools");
            e.HasKey(p => new { p.QuizId, p.PoolId });
            // A pool used by a quiz cannot be deleted (checked by the quiz service).
            e.HasOne(p => p.Pool).WithMany().HasForeignKey(p => p.PoolId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Slotter.Quizzes.QuizAttempt>(e =>
        {
            e.ToTable("QuizAttempts");
            e.Property(a => a.Questions).HasConversion(JsonListConverter<Slotter.Quizzes.AttemptQuestion>(),
                JsonListComparer<Slotter.Quizzes.AttemptQuestion>()).HasColumnType("jsonb").IsRequired();
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(a => new { a.QuizId, a.UserId }, "IX_QuizAttempts_QuizId_UserId");
            // At most one open attempt per quiz and user.
            e.HasIndex(a => new { a.QuizId, a.UserId }, "IX_QuizAttempts_Open").HasFilter("\"SubmittedAt\" IS NULL").IsUnique();
            e.HasIndex(a => a.UserId);
        });

        builder.Entity<Slotter.Projects.ProjectVersion>(e =>
        {
            e.ToTable("ProjectVersions");
            e.Property(v => v.Title).HasMaxLength(Slotter.Projects.Project.TitleMaxLength).IsRequired();
            e.Property(v => v.Content).IsRequired();
            e.Property(v => v.Items).HasConversion(JsonListConverter<Slotter.Projects.ProjectItemSnapshot>(),
                JsonListComparer<Slotter.Projects.ProjectItemSnapshot>()).HasColumnType("jsonb").IsRequired();
            e.HasIndex(v => new { v.ProjectId, v.Number }).IsUnique();
            // The version stays when the account is deleted and shows "anonymous".
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.AuthorId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Slotter.Email.EmailTemplate>(e =>
        {
            e.ToTable("EmailTemplates");
            e.Property(t => t.Type).HasMaxLength(Slotter.Email.EmailTemplate.TypeMaxLength).IsRequired();
            e.Property(t => t.Culture).HasMaxLength(Slotter.Email.EmailTemplate.CultureMaxLength).IsRequired();
            e.Property(t => t.Subject).HasMaxLength(Slotter.Email.EmailTemplate.SubjectMaxLength).IsRequired();
            e.Property(t => t.BodyHtml).HasMaxLength(Slotter.Email.EmailTemplate.BodyMaxLength).IsRequired();
            e.Property(t => t.ActionLabel).HasMaxLength(Slotter.Email.EmailTemplate.ActionLabelMaxLength).IsRequired();
            e.HasIndex(t => new { t.Type, t.Culture }).IsUnique();
        });

        builder.Entity<Slotter.Announcements.AnnouncementRole>(e =>
        {
            e.ToTable("AnnouncementRoles");
            e.HasKey(r => new { r.AnnouncementId, r.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<EventQuestion>(e =>
        {
            e.ToTable("EventQuestions");
            e.Property(q => q.Label).HasMaxLength(EventQuestion.LabelMaxLength).IsRequired();
            e.Property(q => q.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(q => q.Url).HasMaxLength(EventQuestion.UrlMaxLength);
            e.Property(q => q.Choices).HasConversion(JsonListConverter<string>(), JsonListComparer<string>()).IsRequired();
            e.HasIndex(q => new { q.EventId, q.Position });
        });

        builder.Entity<EventRegistration>(e =>
        {
            e.ToTable("EventRegistrations");
            e.HasOne(r => r.Event).WithMany().HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Cascade);
            // Account deletion deletes or anonymizes registrations first (RegistrationDeletionParticipant); SetNull is the fallback.
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(r => new { r.EventId, r.UserId }).IsUnique();
            e.HasIndex(r => r.UserId);
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(r => r.Culture).HasMaxLength(EventRegistration.CultureMaxLength).IsRequired();
            e.Property(r => r.CancellationReason).HasMaxLength(EventRegistration.ReasonMaxLength);
            e.Property(r => r.Fee).HasPrecision(9, 2);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.CancelledById).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.CompletedById).OnDelete(DeleteBehavior.SetNull);
            e.Property(r => r.Answers).HasConversion(JsonListConverter<EventAnswer>(), JsonListComparer<EventAnswer>()).IsRequired();
        });

        builder.Entity<BlockedTime>().HasOne<Event>().WithMany().HasForeignKey(b => b.EventId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Booking>().HasOne<Event>().WithMany().HasForeignKey(b => b.EventId).OnDelete(DeleteBehavior.SetNull);
    }

    private static void ConfigurePayments(ModelBuilder builder)
    {
        builder.Entity<Slotter.Payments.Payment>(e =>
        {
            e.ToTable("Payments", t => t.HasCheckConstraint("CK_Payments_Subject",
                "(\"BookingId\" IS NULL) <> (\"EventRegistrationId\" IS NULL)"));
            e.HasOne<Booking>().WithMany().HasForeignKey(p => p.BookingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<EventRegistration>().WithMany().HasForeignKey(p => p.EventRegistrationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.ById).OnDelete(DeleteBehavior.SetNull);
            e.Property(p => p.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(p => p.Provider).HasMaxLength(Slotter.Payments.Payment.ProviderMaxLength);
            e.Property(p => p.ManualAmount).HasPrecision(11, 2);
            e.Property(p => p.WalletAmount).HasPrecision(11, 2);
            e.Property(p => p.Details).HasMaxLength(Slotter.Payments.Payment.DetailsMaxLength);
            e.HasIndex(p => new { p.BookingId, p.Id });
            e.HasIndex(p => new { p.EventRegistrationId, p.Id });
        });
    }

    private static void ConfigureWallets(ModelBuilder builder)
    {
        builder.Entity<Slotter.Wallets.WalletTransaction>(e =>
        {
            e.ToTable("WalletTransactions", t => t.HasCheckConstraint("CK_WalletTransactions_Amount", "\"Amount\" > 0"));
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(w => w.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(w => w.ById).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Booking>().WithMany().HasForeignKey(w => w.BookingId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<EventRegistration>().WithMany().HasForeignKey(w => w.EventRegistrationId).OnDelete(DeleteBehavior.SetNull);
            e.Property(w => w.Kind).HasConversion<string>().HasMaxLength(16);
            e.Property(w => w.Amount).HasPrecision(11, 2);
            e.Property(w => w.Reason).HasMaxLength(Slotter.Wallets.WalletTransaction.ReasonMaxLength);
            e.HasIndex(w => new { w.UserId, w.Id });
            e.HasIndex(w => w.BookingId);
            e.HasIndex(w => w.EventRegistrationId);
            e.HasIndex(w => w.ById);
        });
    }

    private static void ConfigureBudgets(ModelBuilder builder)
    {
        builder.Entity<Slotter.Budgets.Budget>(e =>
        {
            e.ToTable("Budgets");
            e.Property(p => p.Name).HasMaxLength(Slotter.Budgets.Budget.NameMaxLength).IsRequired();
            e.Property(p => p.Description).HasMaxLength(Slotter.Budgets.Budget.DescriptionMaxLength);
            e.Property(p => p.Amount).HasPrecision(11, 2);
            e.Property(p => p.PurposeMode).HasConversion<string>().HasMaxLength(16);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.CreatedById).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(p => p.Members).WithOne().HasForeignKey(m => m.BudgetId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(p => p.OwnerId);
            e.HasIndex(p => p.CreatedById);
        });

        builder.Entity<Slotter.Budgets.BudgetMember>(e =>
        {
            e.ToTable("BudgetMembers");
            e.HasKey(m => new { m.BudgetId, m.UserId });
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(m => m.UserId);
        });

        builder.Entity<Slotter.Budgets.BudgetChange>(e =>
        {
            e.ToTable("BudgetChanges");
            e.HasOne<Slotter.Budgets.Budget>().WithMany().HasForeignKey(c => c.BudgetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.ActorId).OnDelete(DeleteBehavior.SetNull);
            e.Property(c => c.Kind).HasConversion<string>().HasMaxLength(16);
            e.Property(c => c.Fields).HasConversion(JsonListConverter<Slotter.Budgets.BudgetFieldChange>(),
                JsonListComparer<Slotter.Budgets.BudgetFieldChange>()).HasColumnType("jsonb").IsRequired();
            e.HasIndex(c => c.BudgetId);
        });

        // A charged booking or registration keeps its budget from being deleted (spec budgets, "Change and delete budgets").
        builder.Entity<Booking>(e =>
        {
            e.HasOne<Slotter.Budgets.Budget>().WithMany().HasForeignKey(b => b.BudgetId).OnDelete(DeleteBehavior.Restrict);
            e.Property(b => b.BudgetPurpose).HasMaxLength(Slotter.Budgets.Budget.PurposeMaxLength);
            e.HasIndex(b => b.BudgetId);
        });
        builder.Entity<Event>(e =>
        {
            e.HasOne<Slotter.Budgets.Budget>().WithMany().HasForeignKey(x => x.BudgetId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.BudgetId);
        });
        builder.Entity<EventRegistration>(e =>
        {
            e.HasOne<Slotter.Budgets.Budget>().WithMany().HasForeignKey(r => r.BudgetId).OnDelete(DeleteBehavior.Restrict);
            e.Property(r => r.BudgetPurpose).HasMaxLength(Slotter.Budgets.Budget.PurposeMaxLength);
            e.HasIndex(r => r.BudgetId);
        });
        builder.Entity<Slotter.Payments.Payment>(e =>
        {
            e.HasOne<Slotter.Budgets.Budget>().WithMany().HasForeignKey(p => p.BudgetId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(p => p.BudgetId);
        });
    }

    private static void ConfigureBlockedTimes(ModelBuilder builder)
    {
        builder.Entity<BlockedTime>(e =>
        {
            e.ToTable("BlockedTimes");
            e.Property(b => b.Reason).HasMaxLength(BlockedTime.ReasonMaxLength).IsRequired();
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.CreatedById).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(b => b.Resources).WithOne().HasForeignKey(r => r.BlockedTimeId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(b => new { b.Start, b.End });
        });

        builder.Entity<BlockedTimeResource>(e =>
        {
            e.ToTable("BlockedTimeResources");
            e.HasKey(r => new { r.BlockedTimeId, r.ResourceId });
            e.HasOne(r => r.Resource).WithMany().HasForeignKey(r => r.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(r => r.ResourceId);
        });
    }

    private static void ConfigureBookings(ModelBuilder builder)
    {
        builder.Entity<Booking>(e =>
        {
            e.ToTable("Bookings");
            e.Property(b => b.Note).HasMaxLength(Booking.NoteMaxLength);
            e.Property(b => b.Culture).HasMaxLength(Booking.CultureMaxLength).IsRequired();
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.BookedById).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.CancelledById).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.ChangedById).OnDelete(DeleteBehavior.SetNull);
            e.Property(b => b.ResourceName).HasMaxLength(Resource.NameMaxLength).IsRequired();
            e.Property(b => b.PricePerHour).HasPrecision(9, 2);
            e.Property(b => b.PricePerDay).HasPrecision(9, 2);
            e.HasOne<Resource>().WithMany().HasForeignKey(b => b.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(b => b.Values).WithOne().HasForeignKey(v => v.BookingId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(b => b.Attributes).WithOne().HasForeignKey(a => a.BookingId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(b => b.FieldValues).WithOne().HasForeignKey(v => v.BookingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.CompletedById).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(b => new { b.Start, b.End });
            e.Ignore(b => b.IsCancelled);
            e.Ignore(b => b.IsCompleted);
            e.Ignore(b => b.Total);
        });

        builder.Entity<BookingValue>(e =>
        {
            e.ToTable("BookingValues");
            e.Property(v => v.OptionName).HasMaxLength(ResourceOption.NameMaxLength).IsRequired();
            e.Property(v => v.ValueName).HasMaxLength(ResourceOptionValue.NameMaxLength).IsRequired();
            e.Property(v => v.Price).HasPrecision(9, 2);
            e.Property(v => v.PriceUnit).HasConversion<string>().HasMaxLength(16);
            e.Property(v => v.PriceMode).HasConversion<string>().HasMaxLength(16);
            e.HasOne<ResourceOptionValue>().WithMany().HasForeignKey(v => v.ValueId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<BookingChange>(e =>
        {
            e.ToTable("BookingChanges");
            e.HasOne<Booking>().WithMany().HasForeignKey(c => c.BookingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.ActorId).OnDelete(DeleteBehavior.SetNull);
            e.Property(c => c.Kind).HasConversion<string>().HasMaxLength(16);
            e.Property(c => c.Fields).HasConversion(JsonListConverter<BookingFieldChange>(), JsonListComparer<BookingFieldChange>()).HasColumnType("jsonb").IsRequired();
            e.HasIndex(c => c.BookingId);
        });

        builder.Entity<BookingField>(e =>
        {
            e.ToTable("BookingFields");
            e.Ignore(f => f.Required);
            e.Property(f => f.Name).HasMaxLength(BookingField.NameMaxLength).IsRequired();
            e.Property(f => f.NormalizedName).HasMaxLength(BookingField.NameMaxLength).IsRequired();
            e.HasIndex(f => f.NormalizedName).IsUnique();
            e.Property(f => f.Label).HasMaxLength(BookingField.LabelMaxLength).IsRequired();
            e.Property(f => f.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(f => f.Phase).HasConversion<string>().HasMaxLength(16);
            e.Property(f => f.FilledBy).HasConversion<string>().HasMaxLength(16);
            e.Property(f => f.Url).HasMaxLength(BookingField.UrlMaxLength);
            e.Property(f => f.Choices).HasConversion(JsonListConverter<string>(), JsonListComparer<string>()).IsRequired();
        });

        // A field is deleted only while unassigned (BookingFieldService); the restricting key catches a concurrent assignment.
        builder.Entity<BookingFieldAssignment>(e =>
        {
            e.ToTable("BookingFieldAssignments", t => t.HasCheckConstraint("CK_BookingFieldAssignments_Owner",
                "(\"ResourceId\" IS NULL) <> (\"ResourceGroupId\" IS NULL)"));
            e.HasOne(a => a.Field).WithMany().HasForeignKey(a => a.FieldId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Resource>().WithMany(r => r.FieldAssignments).HasForeignKey(a => a.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ResourceGroup>().WithMany(g => g.FieldAssignments).HasForeignKey(a => a.ResourceGroupId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(a => new { a.ResourceId, a.FieldId }).IsUnique().HasFilter("\"ResourceId\" IS NOT NULL");
            e.HasIndex(a => new { a.ResourceGroupId, a.FieldId }).IsUnique().HasFilter("\"ResourceGroupId\" IS NOT NULL");
            e.HasIndex(a => a.FieldId);
        });

        // Answers keep label and value when the field changes or goes; keyed by booking and field, so they move with the booking.
        builder.Entity<BookingFieldValue>(e =>
        {
            e.ToTable("BookingFieldValues");
            e.Property(v => v.Label).HasMaxLength(BookingField.LabelMaxLength).IsRequired();
            e.Property(v => v.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(v => v.Phase).HasConversion<string>().HasMaxLength(16);
            e.Property(v => v.FilledBy).HasConversion<string>().HasMaxLength(16);
            e.Property(v => v.GivenBy).HasConversion<string>().HasMaxLength(16);
            // Unbounded: a checklist is a JSON array of up to 30 items of 200 characters, escaped by the serializer.
            e.Property(v => v.Value).IsRequired();
            e.Property(v => v.Items).HasConversion(JsonListConverter<string>(), JsonListComparer<string>()).IsRequired();
            e.HasOne<BookingField>().WithMany().HasForeignKey(v => v.FieldId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.GivenById).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(v => v.BookingId);
            e.HasIndex(v => v.FieldId);
        });

        builder.Entity<BookingAttributeValue>(e =>
        {
            e.ToTable("BookingAttributeValues");
            e.HasKey(a => new { a.BookingId, a.Key });
            e.Property(a => a.Key).HasMaxLength(UserAttributeRules.MaxKeyLength);
            e.Property(a => a.Label).HasMaxLength(BookingAttributeDefinition.MaxMaxLength).IsRequired();
            e.Property(a => a.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(a => a.Value).HasMaxLength(BookingAttributeDefinition.MaxMaxLength).IsRequired();
            e.Property(a => a.ValueLabel).HasMaxLength(BookingAttributeDefinition.MaxMaxLength);
        });
    }

    private static void ConfigureResources(ModelBuilder builder)
    {
        builder.Entity<Resource>(e =>
        {
            e.ToTable("Resources");
            e.Property(r => r.Name).HasMaxLength(Resource.NameMaxLength).IsRequired();
            e.Property(r => r.NormalizedName).HasMaxLength(Resource.NameMaxLength).IsRequired();
            e.HasIndex(r => r.NormalizedName).IsUnique();
            e.Property(r => r.Description).HasMaxLength(Resource.DescriptionMaxLength);
            e.Property(r => r.Overrides).HasConversion<int>();
            e.OwnsOne(r => r.Own, ConfigureBookingSettings);
            e.Navigation(r => r.Own).IsRequired();
            e.Property(r => r.OwnDefaultScheduleId).HasColumnName("DefaultScheduleId");
            e.HasOne<OpeningHoursSchedule>().WithMany().HasForeignKey(r => r.OwnDefaultScheduleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Group).WithMany().HasForeignKey(r => r.GroupId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Set).WithMany(r => r.Members).HasForeignKey(r => r.SetId).OnDelete(DeleteBehavior.Restrict);
            // The settings that apply come from the group; every query needs it.
            e.Navigation(r => r.Group).AutoInclude();
            e.HasMany(r => r.Options).WithOne().HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(r => r.OwnAccessRoles).WithOne().HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(r => r.OwnRoleSchedules).WithOne().HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(r => r.OwnAccessRoles).AutoInclude();
            e.Navigation(r => r.OwnRoleSchedules).AutoInclude();
        });

        builder.Entity<ResourceGroup>(e =>
        {
            e.ToTable("ResourceGroups");
            e.Property(g => g.Name).HasMaxLength(ResourceGroup.NameMaxLength).IsRequired();
            e.Property(g => g.NormalizedName).HasMaxLength(ResourceGroup.NameMaxLength).IsRequired();
            e.HasIndex(g => g.NormalizedName).IsUnique();
            e.Property(g => g.Description).HasMaxLength(ResourceGroup.DescriptionMaxLength);
            e.OwnsOne(g => g.Defaults, ConfigureBookingSettings);
            e.Navigation(g => g.Defaults).IsRequired();
            e.HasOne(g => g.DefaultSchedule).WithMany().HasForeignKey(g => g.DefaultScheduleId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(g => g.AccessRoles).WithOne().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(g => g.RoleSchedules).WithOne().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(g => g.AccessRoles).AutoInclude();
            e.Navigation(g => g.RoleSchedules).AutoInclude();
        });

        builder.Entity<ResourceGroupRole>(e =>
        {
            e.ToTable("ResourceGroupRoles");
            e.HasKey(x => new { x.GroupId, x.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.RoleId);
        });

        builder.Entity<ResourceGroupRoleSchedule>(e =>
        {
            e.ToTable("ResourceGroupRoleSchedules");
            e.HasKey(x => new { x.GroupId, x.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OpeningHoursSchedule>().WithMany().HasForeignKey(x => x.ScheduleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.RoleId);
        });

        builder.Entity<ResourceOption>(e =>
        {
            e.ToTable("ResourceOptions");
            e.Property(o => o.Name).HasMaxLength(ResourceOption.NameMaxLength).IsRequired();
            e.Property(o => o.NormalizedName).HasMaxLength(ResourceOption.NameMaxLength).IsRequired();
            e.HasIndex(o => o.NormalizedName).IsUnique();
            e.Property(o => o.DisplayName).HasMaxLength(ResourceOption.NameMaxLength);
            e.Ignore(o => o.ShownName);
            e.Property(o => o.Description).HasMaxLength(ResourceOption.DescriptionMaxLength);
            e.HasMany(o => o.Values).WithOne().HasForeignKey(v => v.OptionId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(o => o.HasReplacingValue);
        });

        builder.Entity<ResourceOptionValue>(e =>
        {
            e.ToTable("ResourceOptionValues");
            e.Property(v => v.Name).HasMaxLength(ResourceOptionValue.NameMaxLength).IsRequired();
            e.Property(v => v.NormalizedName).HasMaxLength(ResourceOptionValue.NameMaxLength).IsRequired();
            e.Property(v => v.Price).HasPrecision(9, 2);
            e.Property(v => v.PriceUnit).HasConversion<string>().HasMaxLength(16);
            e.Property(v => v.PriceMode).HasConversion<string>().HasMaxLength(16);
            e.Property(v => v.EndRule).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(v => new { v.OptionId, v.NormalizedName }).IsUnique();
            e.HasMany(v => v.Roles).WithOne().HasForeignKey(x => x.ValueId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ResourceOptionValueRole>(e =>
        {
            e.ToTable("ResourceOptionValueRoles");
            e.HasKey(x => new { x.ValueId, x.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.RoleId);
        });

        builder.Entity<ResourceOptionAssignment>(e =>
        {
            e.ToTable("ResourceOptionAssignments");
            e.HasKey(x => new { x.ResourceId, x.OptionId });
            e.HasOne(x => x.Option).WithMany().HasForeignKey(x => x.OptionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OptionId);
        });

        builder.Entity<ResourceRole>(e =>
        {
            e.ToTable("ResourceRoles");
            e.HasKey(x => new { x.ResourceId, x.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.RoleId);
        });

        builder.Entity<ResourceRoleSchedule>(e =>
        {
            e.ToTable("ResourceRoleSchedules");
            e.HasKey(x => new { x.ResourceId, x.RoleId });
            e.HasOne<IdentityRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OpeningHoursSchedule>().WithMany().HasForeignKey(x => x.ScheduleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.RoleId);
        });
    }

    /// <summary>Booking settings in the owner's table, one column per value without prefix.</summary>
    private static void ConfigureBookingSettings<TOwner>(OwnedNavigationBuilder<TOwner, BookingSettings> s) where TOwner : class
    {
        s.Property(x => x.Price).HasColumnName("Price").HasPrecision(9, 2);
        s.Property(x => x.PriceUnit).HasColumnName("PriceUnit").HasConversion<string>().HasMaxLength(16);
        s.Property(x => x.SlotMinutes).HasColumnName("SlotMinutes");
        s.Property(x => x.MinDurationMinutes).HasColumnName("MinDurationMinutes");
        s.Property(x => x.EndRule).HasColumnName("EndRule").HasConversion<string>().HasMaxLength(32);
        s.Property(x => x.CancellationDeadlineMinutes).HasColumnName("CancellationDeadlineMinutes");
        s.Property(x => x.BookingHorizonMinutes).HasColumnName("BookingHorizonMinutes");
        s.Property(x => x.BufferBeforeMinutes).HasColumnName("BufferBeforeMinutes");
        s.Property(x => x.BufferAfterMinutes).HasColumnName("BufferAfterMinutes");
        s.Property(x => x.BookableByAll).HasColumnName("BookableByAll");
    }

    private static void ConfigureUserAttributes(ModelBuilder builder)
    {
        builder.Entity<UserAttributeValue>(e =>
        {
            e.ToTable("UserAttributeValues");
            e.HasKey(x => new { x.UserId, x.Key });
            e.Property(x => x.Key).HasMaxLength(UserAttributeRules.MaxKeyLength);
            e.Property(x => x.Value).HasMaxLength(UserAttributeDefinition.MaxMaxLength).IsRequired();
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureEventLog(ModelBuilder builder)
    {
        builder.Entity<EventLogEntry>(e =>
        {
            e.ToTable("EventLogEntries");
            e.Property(x => x.Level).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Type).HasMaxLength(EventLogEntry.TypeMaxLength).IsRequired();
            e.Property(x => x.ActorUserId).HasMaxLength(EventLogEntry.IdMaxLength);
            e.Property(x => x.ActorName).HasMaxLength(EventLogEntry.NameMaxLength);
            e.Property(x => x.SubjectType).HasMaxLength(EventLogEntry.TypeMaxLength);
            e.Property(x => x.SubjectId).HasMaxLength(EventLogEntry.IdMaxLength);
            e.Property(x => x.SubjectName).HasMaxLength(EventLogEntry.NameMaxLength);
            e.Property(x => x.RequestId).HasMaxLength(EventLogEntry.RequestIdMaxLength);
            e.Property(x => x.Details)
                .HasConversion(
                    d => JsonSerializer.Serialize(d, JsonSerializerOptions.Default),
                    json => JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonSerializerOptions.Default) ?? new Dictionary<string, string>(),
                    new ValueComparer<Dictionary<string, string>>(
                        (a, b) => a!.Count == b!.Count && !a.Except(b).Any(),
                        d => d.Aggregate(0, (h, kv) => HashCode.Combine(h, kv.Key, kv.Value)),
                        d => new Dictionary<string, string>(d)))
                .HasColumnType("jsonb")
                .IsRequired();
            e.HasIndex(x => x.OccurredAt);
            e.HasIndex(x => new { x.ActorUserId, x.OccurredAt });
            e.HasIndex(x => new { x.SubjectType, x.SubjectId, x.OccurredAt });
            e.HasIndex(x => new { x.Category, x.OccurredAt });
        });
    }

    private static void ConfigureOpeningHours(ModelBuilder builder)
    {
        builder.Entity<OpeningHoursSchedule>(e =>
        {
            e.ToTable("OpeningHoursSchedules");
            e.Property(s => s.Name).HasMaxLength(OpeningHoursSchedule.NameMaxLength).IsRequired();
            e.Property(s => s.NormalizedName).HasMaxLength(OpeningHoursSchedule.NameMaxLength).IsRequired();
            e.HasIndex(s => s.NormalizedName).IsUnique();
            e.Property(s => s.Color).HasConversion<string>().HasMaxLength(16);
            e.HasOne(s => s.ParentSchedule)
                .WithMany()
                .HasForeignKey(s => s.ParentScheduleId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasMany(s => s.WeeklyWindows)
                .WithOne()
                .HasForeignKey(w => w.ScheduleId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(s => s.Exceptions)
                .WithOne()
                .HasForeignKey(x => x.ScheduleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WeeklyTimeWindow>(e =>
        {
            e.ToTable("OpeningHoursWeeklyWindows");
            e.Ignore(w => w.Window);
        });

        builder.Entity<OpeningHoursException>(e =>
        {
            e.ToTable("OpeningHoursExceptions");
            e.Property(x => x.Reason).HasMaxLength(OpeningHoursException.ReasonMaxLength).IsRequired();
            e.HasMany(x => x.Windows)
                .WithOne()
                .HasForeignKey(w => w.ExceptionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ExceptionTimeWindow>(e =>
        {
            e.ToTable("OpeningHoursExceptionWindows");
            e.Ignore(w => w.Window);
        });
    }

    /// <summary>Stores translations of translatable content as one jsonb column (see <see cref="Localization.ITranslatable"/>).</summary>
    private static void ConfigureTranslations(ModelBuilder builder)
    {
        builder.Entity<Resource>().Property(e => e.Translations).HasTranslations();
        builder.Entity<ResourceGroup>().Property(e => e.Translations).HasTranslations();
        builder.Entity<ResourceOption>().Property(e => e.Translations).HasTranslations();
        builder.Entity<ResourceOptionValue>().Property(e => e.Translations).HasTranslations();
        builder.Entity<Slotter.Announcements.Announcement>().Property(e => e.Translations).HasTranslations();
        builder.Entity<Event>().Property(e => e.Translations).HasTranslations();
        builder.Entity<EventTemplate>().Property(e => e.Translations).HasTranslations();
        builder.Entity<Booking>().Property(e => e.ResourceNameTranslations).HasNameTranslations();
        builder.Entity<BookingValue>().Property(e => e.OptionNameTranslations).HasNameTranslations();
        builder.Entity<BookingValue>().Property(e => e.ValueNameTranslations).HasNameTranslations();
    }

    /// <summary>Stores a list as JSON text.</summary>
    private static ValueConverter<List<T>, string> JsonListConverter<T>() => new(
        v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
        v => JsonSerializer.Deserialize<List<T>>(v, (JsonSerializerOptions?)null) ?? new List<T>());

    /// <summary>Compares JSON lists by content so EF Core detects changes.</summary>
    private static ValueComparer<List<T>> JsonListComparer<T>() => new(
        (a, b) => JsonSerializer.Serialize(a, (JsonSerializerOptions?)null) == JsonSerializer.Serialize(b, (JsonSerializerOptions?)null),
        v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null).GetHashCode(),
        v => JsonSerializer.Deserialize<List<T>>(JsonSerializer.Serialize(v, (JsonSerializerOptions?)null), (JsonSerializerOptions?)null)!);
}

/// <summary>Drops the kind of a <see cref="DateTime"/>, so that UTC and local values can be written to <c>timestamp without time zone</c>.</summary>
public sealed class UnspecifiedDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
    v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified),
    v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified));

internal static class TranslationPropertyExtensions
{
    /// <summary>Translated names of a snapshot (e.g. the resource name of a booking) as one jsonb column.</summary>
    public static PropertyBuilder<Dictionary<string, string>> HasNameTranslations(this PropertyBuilder<Dictionary<string, string>> property) =>
        property.HasJsonDictionary();

    /// <summary>Translations of a translatable item (see <see cref="Localization.ITranslatable"/>) as one jsonb column.</summary>
    public static PropertyBuilder<Dictionary<string, Localization.ContentTranslation>> HasTranslations(
        this PropertyBuilder<Dictionary<string, Localization.ContentTranslation>> property) =>
        property.HasJsonDictionary();

    // Dictionaries compare by content, so EF Core detects changes; the default value lets the migration fill existing rows.
    private static PropertyBuilder<Dictionary<string, T>> HasJsonDictionary<T>(this PropertyBuilder<Dictionary<string, T>> property) =>
        property.HasConversion(
                new ValueConverter<Dictionary<string, T>, string>(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<Dictionary<string, T>>(v, (JsonSerializerOptions?)null) ?? new()),
                new ValueComparer<Dictionary<string, T>>(
                    (a, b) => a!.Count == b!.Count && a.All(p => b.ContainsKey(p.Key) && Equals(b[p.Key], p.Value)),
                    v => v.Aggregate(0, (hash, p) => hash ^ HashCode.Combine(p.Key, p.Value)),
                    v => v.ToDictionary(p => p.Key, p => p.Value)))
            .HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();
}
