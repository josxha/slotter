using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MudBlazor.Services;
using MudBlazor.Translations;
using Serilog;
using Slotter.Authentication;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Calendar;
using Slotter.Branding;
using Slotter.Components;
using Slotter.Configuration;
using Slotter.Components.Account;
using Slotter.Components.Shared;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Localization;
using Slotter.OpeningHours;
using Slotter.Users;

// Commands (backup, restore) take their own arguments; configuration then comes from files and environment variables only.
var builder = WebApplication.CreateBuilder(Slotter.Backups.BackupCommands.IsCommand(args) ? [] : args);

// Technical log: compact JSON to console and a daily rolling file (section "Serilog").
builder.Services.AddSerilog((services, configuration) => configuration
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.With<CalendarFeedTokenEnricher>());

// Add services to the container.
builder.Services.AddAppSettings(builder.Configuration);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    // The HTML editors send the whole text with each change; wiki pages may hold 200,000 characters (default limit 32 KB).
    .AddHubOptions(options => options.MaximumReceiveMessageSize = Slotter.Wiki.WikiPage.ContentMaxLength * 4 + 64 * 1024);

builder.Services.AddMudServices();
// Radzen is used for the email template and wiki editors; its link tool opens Radzen dialogs.
Radzen.ServiceCollectionExtensions.AddRadzenComponents(builder.Services);
builder.Services.AddMudTranslations();
builder.Services.AddScoped<StatusMessages>();

builder.Services.AddAppLocalization();
builder.Services.Configure<RouteOptions>(options => options.LowercaseUrls = true);

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();
builder.Services.AddOidcSignIn(builder.Configuration);

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/account/login";
    options.LogoutPath = "/account/logout";
    options.AccessDeniedPath = "/account/access-denied";
    // Security stamp check outside a view; checks and ends views (view-as).
    options.Events.OnValidatePrincipal = Slotter.ViewAs.ViewEndpoints.ValidatePrincipalAsync;
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ??
                       throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDataChanges();
builder.Services.AddQueryCache(builder.Configuration);
builder.Services.AddDbContext<ApplicationDbContext>((services, options) =>
    options.UseSlotterDatabase(connectionString).UseDataChanges(services).UseQueryCache(services));
// Short-lived contexts for interactive components and services (one context per operation).
builder.Services.AddDbContextFactory<ApplicationDbContext>((services, options) =>
    options.UseSlotterDatabase(connectionString).UseDataChanges(services).UseQueryCache(services), ServiceLifetime.Scoped);
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = true;
        options.Stores.SchemaVersion = DatabaseOptions.IdentitySchema;
    })
    .AddRoles<IdentityRole>()
    .AddClaimsPrincipalFactory<SlotterClaimsPrincipalFactory>()
    .AddUserManager<SlotterUserManager>()
    .AddUserValidator<UniqueEmailValidator>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager<SlotterSignInManager>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<LocalizedIdentityErrorDescriber>();

// Sessions of deactivated users (security stamp changed) end within this interval; see IdentityRevalidatingAuthenticationStateProvider.
builder.Services.Configure<SecurityStampValidatorOptions>(o =>
{
    o.ValidationInterval = IdentityRevalidatingAuthenticationStateProvider.Interval;
});

builder.Services.AddSingleton<ILdapDirectory, LdapDirectory>();
builder.Services.AddSingleton<LdapAuthenticator>();
builder.Services.AddSingleton<SignInModes>();
builder.Services.AddScoped<LdapUserSync>();
builder.Services.AddSingleton<PendingLdapSignIn>();
builder.Services.AddScoped<OidcUserSync>();
builder.Services.AddSingleton<IUserAttributeSource, LdapAttributeSource>();
builder.Services.AddSingleton<IUserAttributeSource, OidcAttributeSource>();

builder.Services.AddAuthorizationBuilder().AddPermissionPolicies();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<Slotter.ViewAs.CurrentView>();
builder.Services.AddScoped<PermissionStore>();
builder.Services.AddScoped<PermissionCache>();
builder.Services.AddScoped<Slotter.ViewAs.ViewService>();
builder.Services.AddScoped<PageAccess>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddScoped<RoleService>();
builder.Services.AddSingleton<UserAttributeCatalog>();
builder.Services.AddScoped<UserAdminService>();
builder.Services.AddScoped<UserProfileService>();

builder.Services.AddScoped<OpeningHoursService>();
builder.Services.AddScoped<ResourceService>();
builder.Services.AddScoped<ResourceGroupService>();
builder.Services.AddScoped<ResourceOptionService>();
builder.Services.AddScoped<Slotter.Bookings.BookingFieldService>();
builder.Services.AddSingleton<LocalClock>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<BookingCalendarService>();
builder.Services.AddScoped<BookingEmailSender>();
builder.Services.AddScoped<BlockedTimeService>();
builder.Services.AddScoped<EventEmailSender>();
builder.Services.AddScoped<EventService>();
builder.Services.AddScoped<EventTemplateService>();
builder.Services.AddScoped<EventRegistrationService>();
builder.Services.AddScoped<Slotter.Announcements.AnnouncementService>();
builder.Services.AddScoped<Slotter.Wiki.WikiService>();
builder.Services.AddScoped<Slotter.Wiki.WikiExport>();
builder.Services.AddScoped<Slotter.Projects.ProjectService>();
builder.Services.AddScoped<Slotter.Quizzes.QuizService>();
builder.Services.AddScoped<Slotter.Budgets.BudgetService>();
builder.Services.AddScoped<Slotter.Wallets.WalletService>();
builder.Services.AddScoped<Slotter.Announcements.AnnouncementEmailSender>();
builder.Services.AddScoped<Slotter.Home.HomeService>();
builder.Services.AddScoped<RegistrationEmailSender>();
builder.Services.AddScoped<Slotter.Components.Pages.Events.EventActions>();
builder.Services.AddScoped<CalendarFeedService>();
builder.Services.AddScoped<IUserDeletionParticipant, BookingDeletionParticipant>();
builder.Services.AddScoped<IUserDeletionParticipant, Slotter.Events.RegistrationDeletionParticipant>();
builder.Services.AddScoped<IUserDeletionParticipant, Slotter.EventLog.EventLogDeletionParticipant>();
builder.Services.AddScoped<IUserDeletionParticipant, Slotter.Events.EventHistoryDeletionParticipant>();
builder.Services.AddScoped<IUserDeletionParticipant, Slotter.Budgets.BudgetDeletionParticipant>();
builder.Services.AddScoped<IUserDeletionParticipant, Slotter.Wallets.WalletDeletionParticipant>();
builder.Services.AddScoped<IUserDeletionParticipant, Slotter.Projects.ProjectDeletionParticipant>();
builder.Services.AddScoped<IUserDeletionParticipant, Slotter.Quizzes.QuizAttemptDeletionParticipant>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<AccountActivity>();
builder.Services.AddSingleton<Slotter.Email.AnonymousEmailLimiter>();
builder.Services.AddSingleton<Slotter.Email.BackgroundEmailQueue>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<Slotter.Email.BackgroundEmailQueue>());
builder.Services.AddScoped<Slotter.DataCleanup.DataCleanupService>();
builder.Services.AddScoped<Slotter.Statistics.UsageStatisticsService>();
builder.Services.AddSingleton<Slotter.Backups.BackupModelProvider>();
builder.Services.AddScoped<Slotter.Backups.BackupService>();
builder.Services.AddSingleton<Slotter.Backups.MaintenanceMonitor>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<Slotter.Backups.MaintenanceMonitor>());
builder.Services.AddSingleton<Slotter.Backups.BackupScheduler>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<Slotter.Backups.BackupScheduler>());
builder.Services.AddHostedService<BookingReminderService>();
builder.Services.AddHostedService<Slotter.Events.WaitingListService>();

builder.Services.AddScoped<IEventRecorder, EventRecorder>();
builder.Services.AddScoped<EventLogQueryService>();
builder.Services.AddHostedService<EventLogRetentionService>();

builder.Services.AddScoped<IEmailService, SmtpEmailService>();
builder.Services.AddScoped<EmailTemplateService>();
builder.Services.AddScoped<IEmailTemplateSource>(sp => sp.GetRequiredService<EmailTemplateService>());
builder.Services.AddScoped<EmailTemplateRenderer>();
builder.Services.AddScoped<AccountEmailSender>();
builder.Services.AddScoped<IEmailSender<ApplicationUser>>(sp => sp.GetRequiredService<AccountEmailSender>());
builder.Services.AddScoped<IAccountEmailSender>(sp => sp.GetRequiredService<AccountEmailSender>());

var app = builder.Build();

if (!app.Environment.IsDevelopment() && !app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailOptions>>().Value.Enabled)
{
    app.Logger.LogWarning("Email is disabled (Email:Enabled=false): new accounts cannot confirm their email address and password reset mails are not sent.");
}

// Apply pending migrations before serving requests, so a deployment needs no manual `dotnet ef database update`.
await app.Services.MigrateDatabaseAsync(DatabaseMigrationExtensions.DefaultTimeout);

if (Slotter.Backups.BackupCommands.IsCommand(args))
{
    Environment.ExitCode = await Slotter.Backups.BackupCommands.RunAsync(app.Services, args, Console.Out);
    return;
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Inside the exception handler (or developer exception page): records the exception as event and rethrows.
app.UseMiddleware<UnhandledExceptionRecorder>();

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseRequestLocalization();

app.UseAntiforgery();
app.UseMiddleware<AccountActivityMiddleware>();
app.UseMiddleware<Slotter.Localization.PreferredCultureMiddleware>();
app.UseMiddleware<AccountPageGateMiddleware>();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Add additional endpoints required by the Identity /account Razor components.
app.MapAdditionalIdentityEndpoints();
Slotter.ViewAs.ViewEndpoints.MapViewAsEndpoints(app);

app.MapCultureEndpoints();
app.MapBackupEndpoints();
app.MapBrandingEndpoints();
app.MapStatisticsEndpoints();
app.MapCalendarFeedEndpoints();
app.MapWikiEndpoints();
_ = app.Services.GetRequiredService<BrandingAssets>(); // reads the logo and tab icon now, so a broken file fails the start

await app.RunAsync();
public partial class Program;
