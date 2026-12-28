using Microsoft.Extensions.Configuration;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Slotter.Bookings;
using Slotter.Configuration;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Users;
using Slotter.Tests.Data;

namespace Slotter.Tests.Authorization;

/// <summary>Identity, permission policies and <see cref="RoleService"/> on a migrated PostgreSQL test database (see <see cref="TestDatabase"/>).</summary>
public sealed class AccessControlFixture : IDisposable
{
    private readonly TestDatabase _database = TestDatabase.Create();

    public ServiceProvider Services { get; }
    public ManualTimeProvider Time { get; } = new();
    public List<string> Logs { get; } = [];
    public FakeAccountEmailSender Invitations { get; } = new();

    /// <summary>Booking settings read on every access, so tests can change them. No attributes by default.</summary>
    public BookingsOptions Bookings { get; } = new();

    /// <summary>Email settings read on every access; enabled by default.</summary>
    public EmailOptions Email { get; } = new() { Enabled = true };

    public AppOptions App { get; } = new() { PublicUrl = "https://slotter.example.org/" };

    public FakeEmailService Emails { get; }

    /// <summary>
    /// Attribute definitions read on every access, so tests can change them: "student-number" (max 10, German label),
    /// "department" (editable by the user, enabled for statistics), "employee-id" (sourced for LDAP accounts).
    /// </summary>
    public UserAttributeOptions Attributes { get; } = new()
    {
        Attributes =
        [
            new() { Key = "student-number", Label = "Student number", Labels = new() { ["de"] = "Matrikelnummer" }, MaxLength = 10 },
            new() { Key = "department", Label = "Department", EditableByUser = true, Statistics = true },
            new() { Key = "employee-id", Label = "Employee ID", EditableByUser = true },
        ],
    };

    public static readonly IReadOnlySet<string> LdapAttributeKeys = new HashSet<string> { "employee-id" };

    /// <summary>Backup settings; the directory is a new temporary directory, deleted with the fixture.</summary>
    public Slotter.Backups.BackupOptions Backups { get; } = new() { Directory = Path.Combine(Path.GetTempPath(), "slotter-backups-" + Guid.NewGuid().ToString("N")) };

    /// <summary>Hits and stores of the query cache.</summary>
    public QueryCacheProbe Cache { get; } = new();

    public AccessControlFixture()
    {
        Emails = new FakeEmailService(Email);
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(new ListLoggerProvider(Logs)));
        services.AddLocalization();
        // Every database test runs with the query cache, so its invalidation is tested by the whole suite.
        services.AddQueryCache(new ConfigurationBuilder().Build(), Cache.Record);
        void Configure(IServiceProvider sp, DbContextOptionsBuilder o)
        {
            o.UseSlotterDatabase(_database.ConnectionString).UseQueryCache(sp);
        }

        services.AddDbContext<ApplicationDbContext>(Configure);
        services.AddDbContextFactory<ApplicationDbContext>(Configure, ServiceLifetime.Scoped);
        services.AddIdentityCore<ApplicationUser>(o => o.Stores.SchemaVersion = DatabaseOptions.IdentitySchema)
            .AddRoles<IdentityRole>()
            .AddUserManager<SlotterUserManager>()
            .AddUserValidator<UniqueEmailValidator>()
            .AddSignInManager<Slotter.Authentication.SlotterSignInManager>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        services.AddHttpContextAccessor();
        services.AddDataProtection();
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.AddAuthorizationBuilder().AddPermissionPolicies();
        services.AddSingleton<TimeProvider>(Time);
        services.AddScoped<Slotter.ViewAs.CurrentView>();
        services.AddScoped<PermissionStore>();
        services.AddScoped<PermissionCache>();
        services.AddScoped<Slotter.ViewAs.ViewService>();
        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        services.AddScoped<RoleService>();
        services.AddScoped<UserAdminService>();
        services.AddSingleton<Slotter.Authentication.ILdapDirectory>(new Slotter.Tests.Authentication.FakeLdapDirectory());
        services.AddSingleton<Slotter.Authentication.LdapAuthenticator>();
        services.AddSingleton<Slotter.Authentication.SignInModes>();
        services.AddScoped<UserProfileService>();
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(Attributes));
        services.AddSingleton<IUserAttributeSource>(new FixedAttributeSource(LoginMethod.Ldap, LdapAttributeKeys));
        services.AddSingleton<UserAttributeCatalog>();
        services.AddSingleton(Invitations);
        services.AddSingleton<IAccountEmailSender>(Invitations);
        services.AddScoped<IEventRecorder, EventRecorder>();
        services.Configure<Slotter.OpeningHours.OpeningHoursOptions>(_ => { });
        services.AddScoped<Slotter.OpeningHours.OpeningHoursService>();
        services.AddScoped<Slotter.Bookables.ResourceService>();
        services.AddScoped<Slotter.Bookables.ResourceGroupService>();
        services.AddScoped<Slotter.Bookables.ResourceOptionService>();
        services.AddScoped<Slotter.Bookings.BookingFieldService>();
        services.AddSingleton<IOptionsMonitor<BookingsOptions>>(new StaticOptionsMonitor<BookingsOptions>(Bookings));
        services.AddSingleton<IOptionsMonitor<EmailOptions>>(new StaticOptionsMonitor<EmailOptions>(Email));
        services.AddSingleton<IOptionsMonitor<AppOptions>>(new StaticOptionsMonitor<AppOptions>(App));
        services.AddSingleton<IOptions<AppOptions>>(Options.Create(App));
        services.AddSingleton<IEmailService>(Emails);
        services.AddScoped<EmailTemplateService>();
        services.AddScoped<IEmailTemplateSource>(sp => sp.GetRequiredService<EmailTemplateService>());
        services.AddScoped<EmailTemplateRenderer>();
        services.AddSingleton<LocalClock>();
        services.AddScoped<BookingService>();
        services.AddScoped<BookingCalendarService>();
        services.AddScoped<BookingEmailSender>();
        services.AddScoped<Slotter.BlockedTimes.BlockedTimeService>();
        services.AddScoped<Slotter.Events.EventEmailSender>();
        services.AddScoped<Slotter.Events.EventService>();
        services.AddScoped<Slotter.Events.EventTemplateService>();
        services.AddScoped<Slotter.Events.RegistrationEmailSender>();
        services.AddScoped<Slotter.Events.EventRegistrationService>();
        services.AddScoped<Slotter.Announcements.AnnouncementService>();
        services.AddScoped<Slotter.Wiki.WikiService>();
        services.AddScoped<Slotter.Wiki.WikiExport>();
        services.AddScoped<Slotter.Projects.ProjectService>();
        services.AddScoped<Slotter.Quizzes.QuizService>();
        services.AddScoped<Slotter.Budgets.BudgetService>();
        services.AddScoped<Slotter.Wallets.WalletService>();
        services.AddScoped<Slotter.Announcements.AnnouncementEmailSender>();
        services.AddScoped<Slotter.Home.HomeService>();
        services.AddScoped<IUserDeletionParticipant, BookingDeletionParticipant>();
        services.AddScoped<IUserDeletionParticipant, Slotter.Events.RegistrationDeletionParticipant>();
        services.AddScoped<IUserDeletionParticipant, EventLogDeletionParticipant>();
        services.AddScoped<IUserDeletionParticipant, Slotter.Events.EventHistoryDeletionParticipant>();
        services.AddScoped<IUserDeletionParticipant, Slotter.Budgets.BudgetDeletionParticipant>();
        services.AddScoped<IUserDeletionParticipant, Slotter.Wallets.WalletDeletionParticipant>();
        services.AddScoped<IUserDeletionParticipant, Slotter.Projects.ProjectDeletionParticipant>();
        services.AddScoped<IUserDeletionParticipant, Slotter.Quizzes.QuizAttemptDeletionParticipant>();
        services.AddMemoryCache();
        services.AddScoped<AccountActivity>();
        services.AddScoped<Slotter.Localization.PreferredCultures>();
        services.AddScoped<Slotter.DataCleanup.DataCleanupService>();
        services.AddScoped<Slotter.Statistics.UsageStatisticsService>();
        services.AddSingleton<BookingReminderService>();
        services.AddOptions<EventLogOptions>().ValidateDataAnnotations();
        services.AddScoped<EventLogQueryService>();
        services.AddSingleton<EventLogRetentionService>();
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new Microsoft.Extensions.Hosting.Internal.HostingEnvironment
        {
            ContentRootPath = Path.GetTempPath(), EnvironmentName = "Testing", ApplicationName = "Slotter",
        });
        services.AddSingleton(Options.Create(Backups));
        services.AddSingleton<Slotter.Backups.BackupModelProvider>();
        services.AddSingleton<Slotter.Backups.MaintenanceMonitor>();
        services.AddScoped<Slotter.Backups.BackupService>();
        services.AddSingleton<Slotter.Backups.BackupScheduler>();
        Services = services.BuildServiceProvider();
    }

    public void Dispose()
    {
        AssertOnlyCatalogCached();
        Services.Dispose();
        _database.Dispose();
        if (Directory.Exists(Backups.Directory))
        {
            Directory.Delete(Backups.Directory, recursive: true);
        }
    }

    /// <summary>Fails the test if any cached query result read a table outside <see cref="QueryCache.CachedTypes"/>.</summary>
    private void AssertOnlyCatalogCached()
    {
        using var scope = Services.CreateScope();
        Cache.AssertOnlyCatalogCached(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Model);
    }

    public RoleService Roles(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<RoleService>();

    /// <summary>Creates a user through <see cref="SlotterUserManager"/>; a given email address counts as confirmed.</summary>
    public async Task<ApplicationUser> CreateUserAsync(string userName, string? firstName = null, string? lastName = null, string? email = null)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = userName, FirstName = firstName, LastName = lastName, Email = email, EmailConfirmed = email is not null };
        var result = await users.CreateAsync(user);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return user;
    }

    /// <summary>All stored events, oldest first.</summary>
    public async Task<List<EventLogEntry>> EventsAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.EventLogEntries.AsNoTracking().OrderBy(e => e.Id).ToListAsync();
    }

    public Task<string> AdministratorRoleIdAsync() => Task.FromResult(BuiltInRoles.AdministratorId);

    public async Task<bool> IsInRoleAsync(ApplicationUser user, string role)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await users.IsInRoleAsync((await users.FindByIdAsync(user.Id))!, role);
    }

    public static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id), new Claim(ClaimTypes.Name, user.UserName!)], "Test"));

    /// <summary>Records invitations instead of sending them. <see cref="Succeed"/> = false simulates a failed send.</summary>
    public sealed class FakeAccountEmailSender : IAccountEmailSender
    {
        public List<(string UserName, string Email, string Link)> Sent { get; } = [];
        public bool Succeed { get; set; } = true;

        public Task<bool> SendInvitationAsync(ApplicationUser user, string email, string setPasswordLink, CancellationToken ct = default)
        {
            if (Succeed)
            {
                Sent.Add((user.UserName!, email, setPasswordLink));
            }

            return Task.FromResult(Succeed);
        }

        public List<(string UserName, string Email)> RegistrationAttempts { get; } = [];

        public Task<bool> SendRegistrationAttemptAsync(ApplicationUser owner, string email, CancellationToken ct = default)
        {
            if (Succeed)
            {
                RegistrationAttempts.Add((owner.UserName!, email));
            }

            return Task.FromResult(Succeed);
        }
    }

    /// <summary>Records sent emails. Like the real service, sends nothing while email is disabled; <see cref="Succeed"/> = false simulates a failure.</summary>
    public sealed class FakeEmailService(EmailOptions options) : IEmailService
    {
        private readonly List<EmailMessage> _sent = [];

        /// <summary>Sent emails; reading waits for <see cref="Pending"/> first.</summary>
        public List<EmailMessage> Sent
        {
            get
            {
                if (Pending?.Invoke() is { } pending && !pending.Wait(TimeSpan.FromSeconds(30)))
                {
                    throw new TimeoutException("Queued emails were not sent within 30 s.");
                }

                return _sent;
            }
        }

        /// <summary>Emails the app sends after a response, e.g. <c>BackgroundEmailQueue.WhenIdleAsync</c>.</summary>
        public Func<Task>? Pending { get; set; }

        public bool Succeed { get; set; } = true;

        /// <summary>Calls of <see cref="SendAsync"/>, failed ones included.</summary>
        public int Attempts { get; private set; }

        /// <summary>Runs before a message is recorded, e.g. to change data while a send is in progress.</summary>
        public Func<EmailMessage, Task>? OnSend { get; set; }

        public async Task<bool> SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            Attempts++;
            if (!options.Enabled || !Succeed)
            {
                return false;
            }

            if (OnSend is { } onSend)
            {
                await onSend(message);
            }

            lock (_sent)
            {
                _sent.Add(message);
            }

            return true;
        }
    }

    public sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;
        public T Get(string? name) => value;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    public sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2027, 1, 4, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;

        /// <summary>Sets the time to a wall-clock time in Europe/Berlin (the default installation time zone).</summary>
        public void SetLocal(DateTime local) =>
            _now = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin")), TimeSpan.Zero);
    }

    private sealed class ListLoggerProvider(List<string> logs) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ListLogger(logs);

        public void Dispose()
        {
        }

        private sealed class ListLogger(List<string> logs) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (logs)
                {
                    logs.Add(formatter(state, exception));
                }
            }
        }
    }
}

/// <summary>Attribute source with fixed keys.</summary>
public sealed class FixedAttributeSource(LoginMethod method, IReadOnlySet<string> keys) : IUserAttributeSource
{
    public LoginMethod Method => method;

    public IReadOnlySet<string> Keys => keys;
}
