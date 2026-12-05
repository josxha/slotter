using Microsoft.Extensions.Configuration;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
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

namespace Slotter.Tests.Authorization;

/// <summary>Identity, permission policies and <see cref="RoleService"/> on a migrated SQLite in-memory database.</summary>
public sealed class AccessControlFixture : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly string? _file;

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
    /// "department" (editable by the user), "employee-id" (sourced for LDAP accounts).
    /// </summary>
    public UserAttributeOptions Attributes { get; } = new()
    {
        Attributes =
        [
            new() { Key = "student-number", Label = "Student number", Labels = new() { ["de"] = "Matrikelnummer" }, MaxLength = 10 },
            new() { Key = "department", Label = "Department", EditableByUser = true },
            new() { Key = "employee-id", Label = "Employee ID", EditableByUser = true },
        ],
    };

    public static readonly IReadOnlySet<string> LdapAttributeKeys = new HashSet<string> { "employee-id" };

    /// <param name="useFile">
    /// True: temporary database file, each context opens its own connection (for concurrency tests).
    /// False: one shared in-memory connection.
    /// </param>
    /// <summary>Hits and stores of the query cache.</summary>
    public List<EFCoreSecondLevelCacheInterceptor.EFCacheableLogEvent> CacheEvents { get; } = [];

    public AccessControlFixture(bool useFile = false)
    {
        Emails = new FakeEmailService(Email);
        _file = useFile ? Path.Combine(Path.GetTempPath(), $"slotter-test-{Guid.NewGuid():N}.db") : null;
        _connection = new SqliteConnection(_file is null ? "DataSource=:memory:" : $"DataSource={_file};Pooling=false");
        _connection.Open();
        SqliteFunctions.Register(_connection);
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(new ListLoggerProvider(Logs)));
        services.AddLocalization();
        // Every database test runs with the query cache, so its invalidation is tested by the whole suite.
        services.AddQueryCache(new ConfigurationBuilder().Build(), e =>
        {
            lock (CacheEvents)
            {
                CacheEvents.Add(e);
            }
        });
        void Configure(IServiceProvider sp, DbContextOptionsBuilder o)
        {
            if (_file is null)
            {
                o.UseSqlite(_connection);
            }
            else
            {
                o.UseSqlite($"DataSource={_file};Pooling=false").AddInterceptors(SqliteFunctions.Interceptor);
            }

            o.UseQueryCache(sp);
        }

        services.AddDbContext<ApplicationDbContext>(Configure);
        services.AddDbContextFactory<ApplicationDbContext>(Configure, ServiceLifetime.Scoped);
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddUserManager<SlotterUserManager>()
            .AddSignInManager<Slotter.Authentication.SlotterSignInManager>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        services.AddHttpContextAccessor();
        services.AddDataProtection();
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.AddAuthorizationBuilder().AddPermissionPolicies();
        services.AddSingleton<TimeProvider>(Time);
        services.AddScoped<PermissionStore>();
        services.AddScoped<PermissionCache>();
        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        services.AddScoped<RoleService>();
        services.AddScoped<UserAdminService>();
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
        services.AddSingleton<IOptionsMonitor<BookingsOptions>>(new StaticOptionsMonitor<BookingsOptions>(Bookings));
        services.AddSingleton<IOptionsMonitor<EmailOptions>>(new StaticOptionsMonitor<EmailOptions>(Email));
        services.AddSingleton<IOptionsMonitor<AppOptions>>(new StaticOptionsMonitor<AppOptions>(App));
        services.AddSingleton<IOptions<AppOptions>>(Options.Create(App));
        services.AddSingleton<IEmailService>(Emails);
        services.AddScoped<EmailTemplateRenderer>();
        services.AddSingleton<LocalClock>();
        services.AddScoped<BookingService>();
        services.AddScoped<BookingEmailSender>();
        services.AddScoped<Slotter.BlockedTimes.BlockedTimeService>();
        services.AddScoped<IUserDeletionParticipant, BookingDeletionParticipant>();
        services.AddSingleton<BookingReminderService>();
        services.AddOptions<EventLogOptions>().ValidateDataAnnotations();
        services.AddScoped<EventLogQueryService>();
        services.AddSingleton<EventLogRetentionService>();
        Services = services.BuildServiceProvider();

        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.Migrate();
    }

    public void Dispose()
    {
        AssertOnlyCatalogCached();
        Services.Dispose();
        _connection.Dispose();
        if (_file is not null)
        {
            File.Delete(_file);
        }
    }

    /// <summary>Fails the test if any cached query result read a table outside <see cref="QueryCache.CachedTypes"/>.</summary>
    private void AssertOnlyCatalogCached()
    {
        using var scope = Services.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Model;
        var cached = QueryCache.CachedTypes.Select(t => model.FindEntityType(t)!.GetTableName()!).ToHashSet();
        var others = model.GetEntityTypes().Select(t => t.GetTableName()).OfType<string>().Where(t => !cached.Contains(t)).Distinct().ToList();
        List<string> stored;
        lock (CacheEvents)
        {
            stored = CacheEvents.Where(e => e.EventId == EFCoreSecondLevelCacheInterceptor.CacheableLogEventId.QueryResultCached)
                .Select(e => e.CommandText ?? "").ToList();
        }

        var leaked = stored.FirstOrDefault(sql => others.Any(t => sql.Contains($"\"{t}\"", StringComparison.Ordinal)));
        Assert.True(leaked is null, $"Query outside the catalog was cached: {leaked}");
    }

    public RoleService Roles(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<RoleService>();

    /// <summary>Creates a user through <see cref="SlotterUserManager"/>.</summary>
    public async Task<ApplicationUser> CreateUserAsync(string userName, string? firstName = null, string? lastName = null, string? email = null)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = userName, FirstName = firstName, LastName = lastName, Email = email };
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

    public async Task<string> AdministratorRoleIdAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Roles.Where(r => r.NormalizedName == Slotter.Authorization.Roles.NormalizedAdministrator).Select(r => r.Id).SingleAsync();
    }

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
        public List<(string UserName, string Email, string? Link)> Sent { get; } = [];
        public bool Succeed { get; set; } = true;

        public Task<bool> SendInvitationAsync(ApplicationUser user, string email, string? setPasswordLink, CancellationToken ct = default)
        {
            if (Succeed)
            {
                Sent.Add((user.UserName!, email, setPasswordLink));
            }

            return Task.FromResult(Succeed);
        }
    }

    /// <summary>Records sent emails. Like the real service, sends nothing while email is disabled; <see cref="Succeed"/> = false simulates a failure.</summary>
    public sealed class FakeEmailService(EmailOptions options) : IEmailService
    {
        public List<EmailMessage> Sent { get; } = [];
        public bool Succeed { get; set; } = true;

        /// <summary>Runs before a message is recorded, e.g. to change data while a send is in progress.</summary>
        public Func<EmailMessage, Task>? OnSend { get; set; }

        public async Task<bool> SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            if (!options.Enabled || !Succeed)
            {
                return false;
            }

            if (OnSend is { } onSend)
            {
                await onSend(message);
            }

            lock (Sent)
            {
                Sent.Add(message);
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
