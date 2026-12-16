using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;

namespace Slotter.AcceptanceTests.Support;

/// <summary>
/// State of one scenario: the running app, the browser page and the test data created by steps.
/// Steps arrange data through the app's services and act and assert only through the browser.
/// </summary>
public sealed class SlotterDriver
{
    public const string Password = "Secret-123";

    private readonly Dictionary<string, ApplicationUser> _users = new();
    private readonly Dictionary<string, string> _roles = new();
    private readonly Dictionary<string, int> _resources = new();
    private IBrowserContext? _context;
    private IPage? _page;
    private int? _schedule;
    private ApplicationUser? _admin;

    public SlotterServer Server { get; } = new();

    /// <summary>UI language of the browser; only settable before the first <see cref="PageAsync"/>.</summary>
    public string Locale
    {
        get;
        set => field = _page is null ? value : throw new InvalidOperationException("Set the UI language before the first page is opened.");
    } = "en-US";

    /// <summary>Culture of <see cref="Locale"/>, to format dates and times as the app shows them.</summary>
    public System.Globalization.CultureInfo Culture => System.Globalization.CultureInfo.GetCultureInfo(Locale);

    /// <summary>Id of the last booking created by a step.</summary>
    public int? LastBookingId { get; private set; }

    /// <summary>The browser page, opened on first use.</summary>
    public async Task<IPage> PageAsync()
    {
        if (_page is null)
        {
            _context = await Browser.NewContextAsync(new()
            {
                BaseURL = Server.BaseUrl,
                Locale = Locale,
                TimezoneId = SlotterServer.TimeZone,
                ViewportSize = new() { Width = 1280, Height = 900 },
            });
            await _context.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true });
            _page = await _context.NewPageAsync();
        }

        return _page;
    }

    /// <summary>
    /// Opens <paramref name="path"/> and, if the page has interactive components, waits until the server rendered them over the
    /// Blazor circuit. Input into the prerendered page before that is lost.
    /// </summary>
    public async Task<IPage> GotoAsync(string path)
    {
        var page = await PageAsync();
        var rendered = new TaskCompletionSource();
        void OnWebSocket(object? sender, IWebSocket socket)
        {
            if (socket.Url.Contains("/_blazor"))
            {
                socket.FrameReceived += (_, frame) =>
                {
                    if (frame.Binary is { } data && data.AsSpan().IndexOf("JS.RenderBatch"u8) >= 0)
                    {
                        rendered.TrySetResult();
                    }
                };
            }
        }

        page.WebSocket += OnWebSocket;
        try
        {
            await page.GotoAsync(path);
            // Prerendered interactive components leave markers for the circuit.
            if (await page.EvaluateAsync<bool>("() => document.documentElement.innerHTML.includes('Blazor:{\"type\":\"server\"')"))
            {
                await rendered.Task.WaitAsync(TimeSpan.FromSeconds(30));
            }
        }
        finally
        {
            page.WebSocket -= OnWebSocket;
        }

        return page;
    }

    /// <summary>
    /// Writes the page as accessibility tree to the test output and saves the trace of a failed scenario to
    /// <c>TestResults/playwright/</c> (open with <c>playwright show-trace</c> or https://trace.playwright.dev).
    /// </summary>
    public async Task SaveTraceAsync(string name)
    {
        if (_context is null || _page is null)
        {
            return;
        }

        Console.WriteLine($"Page {_page.Url}:\n{await _page.Locator("body").AriaSnapshotAsync()}");

        var file = Path.Combine(TraceDirectory, string.Concat(name.Select(c => char.IsLetterOrDigit(c) ? c : '-')) + ".zip");
        Directory.CreateDirectory(TraceDirectory);
        await _context.Tracing.StopAsync(new() { Path = file });
        Console.WriteLine($"Playwright trace: {file}");
    }

    /// <summary>Environment variable <c>SLOTTER_TEST_TRACES</c>, else <c>TestResults/playwright</c> in the build output.</summary>
    public static string TraceDirectory =>
        Environment.GetEnvironmentVariable("SLOTTER_TEST_TRACES") is { Length: > 0 } dir ? dir : Path.Combine(AppContext.BaseDirectory, "TestResults", "playwright");

    internal static IBrowser Browser { get; set; } = null!;

    public ApplicationUser User(string userName) =>
        _users.TryGetValue(userName, out var user) ? user : throw new InvalidOperationException($"User \"{userName}\" was not created by a step.");

    /// <summary>Names of the resources created by steps.</summary>
    public IReadOnlyCollection<string> ResourceNames => _resources.Keys;

    public int Resource(string name) =>
        _resources.TryGetValue(name, out var id) ? id : throw new InvalidOperationException($"Resource \"{name}\" was not created by a step.");

    /// <summary>
    /// Creates an account <paramref name="userName"/> (password <see cref="Password"/>, email <c>{userName}@example.org</c>) with a
    /// role "{userName} role" that holds <paramref name="permissions"/>; no role if there are none.
    /// </summary>
    public async Task<ApplicationUser> CreateUserAsync(string userName, IReadOnlyCollection<string> permissions)
    {
        // The first account becomes administrator; create the setup account first.
        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = userName, Email = $"{userName}@example.org", EmailConfirmed = true };
        Check((await users.CreateAsync(user, Password)).Succeeded, $"create user {userName}");
        _users[userName] = user;
        if (permissions.Count > 0)
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
            var role = await roles.SaveAsync(admin, null, $"{userName} role", permissions);
            Check(role.Succeeded, $"create role of {userName}");
            Check((await roles.AddMemberAsync(admin, role.Id!, user.Id)).Succeeded, $"add {userName} to role");
            _roles[userName] = role.Id!;
        }

        return user;
    }

    /// <summary>The permission constant for a name as the specs write it, e.g. "book resources" or "View bookings".</summary>
    public static string Permission(string name)
    {
        var key = name.Replace(" ", "");
        return Permissions.All.SingleOrDefault(p => p.Equals(key, StringComparison.OrdinalIgnoreCase))
               ?? throw new ArgumentException($"Unknown permission \"{name}\".");
    }

    /// <summary>Creates resource <paramref name="name"/> (1 instance, 30-minute slots, 5.00 per hour) open Monday–Friday 12:00–18:00.</summary>
    /// <remarks>
    /// With <paramref name="accessFor"/> only these users (through the role of <see cref="CreateUserAsync"/>) may book it; an empty list
    /// leaves only a role "{name} access" without members.
    /// </remarks>
    public async Task<int> CreateResourceAsync(string name, IReadOnlyCollection<string>? accessFor = null)
    {
        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        List<ResourceRole> roles = [];
        if (accessFor is not null)
        {
            var roleIds = accessFor.Select(u => _roles.TryGetValue(u, out var id) ? id : throw new InvalidOperationException($"\"{u}\" has no role.")).ToList();
            if (roleIds.Count == 0)
            {
                var role = await scope.ServiceProvider.GetRequiredService<RoleService>().SaveAsync(admin, null, $"{name} access", []);
                Check(role.Succeeded, $"create access role of {name}");
                roleIds.Add(role.Id!);
            }

            roles.AddRange(roleIds.Select(id => new ResourceRole { RoleId = id, Kind = ResourceRoleKind.Access }));
        }

        var resource = new Resource
        {
            Name = name,
            PricePerHour = 5m,
            Instances = 1,
            SlotMinutes = 30,
            DefaultScheduleId = await ScheduleAsync(),
            BookableByAll = accessFor is null,
            Roles = roles,
        };
        var result = await scope.ServiceProvider.GetRequiredService<ResourceService>().SaveAsync(admin, resource);
        Check(result.Succeeded, $"create resource {name}: {string.Join(", ", result.Errors.Select(e => e.Code))}");
        return _resources[name] = result.Id!.Value;
    }

    /// <summary>Books <paramref name="resource"/> for <paramref name="userName"/> from <paramref name="start"/> to <paramref name="end"/> (local times).</summary>
    public async Task<int> BookAsync(string userName, string resource, DateTime start, DateTime end)
    {
        using var scope = Server.Services.CreateScope();
        var user = User(userName);
        var request = new BookingRequest(user.Id, start, end, [new BookingRequestItem(Resource(resource), [])]);
        var result = await scope.ServiceProvider.GetRequiredService<BookingService>().CreateAsync(AccessControlFixture.Principal(user), request);
        Check(result.Succeeded, $"book {resource}: {string.Join(", ", result.Problems)}");
        LastBookingId = result.Id!.Value;
        return LastBookingId.Value;
    }

    /// <summary>Opening hours "Lab": Monday–Friday 12:00–18:00, created on first use.</summary>
    private async Task<int> ScheduleAsync()
    {
        if (_schedule is { } id)
        {
            return id;
        }

        var schedule = new OpeningHoursSchedule { Name = "Lab" };
        for (var day = DayOfWeek.Monday; day <= DayOfWeek.Friday; day++)
        {
            schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 12 * 60, EndMinute = 18 * 60 });
        }

        using var scope = Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OpeningHoursService>().SaveAsync(await AdminAsync(), schedule);
        Check(result.Succeeded, "create opening hours");
        return (_schedule = result.Id!.Value).Value;
    }

    /// <summary>Account "setup-admin" that arranges the data; as first account it becomes administrator. Not meant to sign in.</summary>
    private async Task<ClaimsPrincipal> AdminAsync()
    {
        if (_admin is null)
        {
            using var scope = Server.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var admin = new ApplicationUser { UserName = "setup-admin", Email = "setup-admin@example.org", EmailConfirmed = true };
            Check((await users.CreateAsync(admin)).Succeeded, "create setup-admin");
            Check(await users.IsInRoleAsync(admin, Roles.Administrator), "setup-admin is administrator");
            _admin = admin;
        }

        return AccessControlFixture.Principal(_admin);
    }

    private static void Check(bool succeeded, string step)
    {
        if (!succeeded)
        {
            throw new InvalidOperationException($"Arranging test data failed: {step}.");
        }
    }

    /// <summary>Closes the browser context and stops the app; called by <see cref="Hooks"/> after each scenario.</summary>
    public async Task StopAsync()
    {
        if (_context is not null)
        {
            await _context.DisposeAsync();
        }

        await Server.DisposeAsync();
    }
}
