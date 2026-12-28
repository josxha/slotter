using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;

namespace Slotter.AcceptanceTests.Support;

/// <summary>
/// State of one scenario: the running app, the browser page, the acting user and the test data created by steps.
/// Steps arrange data through the app's services and act and assert only through the browser. The app starts on first use, so
/// scenarios without bound steps cost nothing.
/// </summary>
public sealed class SlotterDriver
{
    public const string Password = "Secret-123";

    private readonly Dictionary<string, ApplicationUser> _users = new();
    private readonly Dictionary<string, string> _roles = new();
    private readonly Dictionary<string, int> _resources = new();
    private IBrowserContext? _context;
    private IPage? _page;
    private ApplicationUser? _admin;

    private SlotterServer? _server;

    public SlotterServer Server => _server ??= new SlotterServer(_settings, UseSmtp, UseOidc);

    /// <summary>Registers <see cref="SlotterServer.Oidc"/> as the OIDC provider; only before the app starts.</summary>
    public bool UseOidc { get; set; }

    /// <summary>
    /// A client for the app's account forms without a browser: keeps cookies, does not follow redirects. Post forms with
    /// <c>Slotter.Tests.Web.FormPosts.PostFormAsync</c>.
    /// </summary>
    public HttpClient HttpClient() =>
        new(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new System.Net.CookieContainer() }) { BaseAddress = new Uri(Server.BaseUrl) };

    /// <summary>Sends email through the app's SMTP service instead of <see cref="SlotterServer.Emails"/>; only before the app starts.</summary>
    public bool UseSmtp { get; set; }

    /// <summary>Whether <see cref="Server"/> was started; <see cref="Configure"/> works only before.</summary>
    public bool HasServerStarted => _server is not null;

    private readonly Dictionary<string, string> _settings = new();

    /// <summary>Sets configuration <paramref name="key"/>; only before the app starts.</summary>
    public void Configure(string key, string value)
    {
        if (_server is not null)
        {
            throw new InvalidOperationException($"Set {key} before a step arranges data or opens a page.");
        }

        _settings[key] = value;
    }

    /// <summary>The settings steps configured so far, e.g. for a startup check outside the shared server.</summary>
    public IReadOnlyDictionary<string, string> Settings => _settings;

    /// <summary>Whether a step turned off sign-in with passwords stored in Slotter (<c>Accounts:AllowLocalSignIn</c>).</summary>
    public bool LocalSignInOff => _settings.GetValueOrDefault("Accounts:AllowLocalSignIn") == "false";

    /// <summary>
    /// Makes <paramref name="userName"/> an LDAP account known to the fake directory with the same password, so it can still sign in
    /// through the sign-in form while local sign-in is off.
    /// </summary>
    public async Task MoveToDirectoryAsync(string userName)
    {
        Server.Ldap.Add(userName, Password, new Dictionary<string, string?> { ["mail"] = $"{userName}@example.org" });
        await UpdateUserAsync(userName, user => user.LoginMethod = LoginMethod.Ldap);
    }

    /// <summary>The user the spec means with "the user"; the last user a step named or created.</summary>
    public string? Actor { get; set; }

    /// <summary>The user signed in in the browser, null if none.</summary>
    public string? SignedIn { get; private set; }

    /// <summary>
    /// Pages a <c>When</c> step opened one after another, e.g. "the resource, group or option page", with whether the access denied
    /// page was shown, for the <c>Then</c> step to check.
    /// </summary>
    public List<(string Path, bool Denied)> ShownPages { get; } = [];

    /// <summary>UI language of the browser; only settable before the first <see cref="PageAsync"/>.</summary>
    public string Locale
    {
        get;
        set => field = _page is null ? value : throw new InvalidOperationException("Set the UI language before the first page is opened.");
    } = "en-US";

    /// <summary>Culture of <see cref="Locale"/>, to format dates and times as the app shows them.</summary>
    public System.Globalization.CultureInfo Culture => System.Globalization.CultureInfo.GetCultureInfo(Locale);

    /// <summary>The culture the app resolves <see cref="Locale"/> to (only neutral cultures are supported), to format text as the app does.</summary>
    public System.Globalization.CultureInfo UiCulture => System.Globalization.CultureInfo.GetCultureInfo(Culture.TwoLetterISOLanguageName);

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
    /// Blazor circuit and sent nothing for <see cref="QuietTime"/>. Input into the prerendered page before that is lost.
    /// </summary>
    public async Task<IPage> GotoAsync(string path)
    {
        var page = await PageAsync();
        var rendered = new TaskCompletionSource();
        // Written on Playwright's event thread.
        long lastFrame = DateTime.UtcNow.Ticks;
        void OnWebSocket(object? sender, IWebSocket socket)
        {
            if (socket.Url.Contains("/_blazor"))
            {
                socket.FrameReceived += (_, frame) =>
                {
                    Interlocked.Exchange(ref lastFrame, DateTime.UtcNow.Ticks);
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
            var response = await page.GotoAsync(path);
            // Prerendered interactive components leave markers for the circuit in the HTML the server sent; the DOM may have
            // replaced them already.
            if (response is not null && (await response.TextAsync()).Contains("Blazor:{\"type\":\"server\""))
            {
                await rendered.Task.WaitAsync(TimeSpan.FromSeconds(30));
                // Components that load data render again; wait until the circuit is quiet, so input is not overwritten.
                var deadline = DateTime.UtcNow.AddSeconds(10);
                while (DateTime.UtcNow - new DateTime(Interlocked.Read(ref lastFrame)) < QuietTime && DateTime.UtcNow < deadline)
                {
                    await Task.Delay(50);
                }
            }
        }
        finally
        {
            page.WebSocket -= OnWebSocket;
        }

        return page;
    }

    private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// Fills <paramref name="input"/> and checks that the value stayed, so input lost to a late render fails here and not in a later
    /// step.
    /// </summary>
    public static async Task FillAsync(ILocator input, string value)
    {
        await input.FillAsync(value);
        await Assertions.Expect(input).ToHaveValueAsync(value);
    }

    /// <summary>Whether the current page is the access denied page.</summary>
    public async Task<bool> IsAccessDeniedAsync() => AccessDenied.IsMatch(new Uri((await PageAsync()).Url).AbsolutePath);

    public async Task ExpectAccessDeniedAsync() => await Assertions.Expect(await PageAsync()).ToHaveURLAsync(AccessDenied);

    /// <summary>For checks of a page's content: a step that opened a page the user may not see fails here and not by accident.</summary>
    /// <summary>The page's language is German (<c>de</c> or a regional variant such as <c>de-DE</c>).</summary>
    public async Task ExpectGermanAsync() =>
        await Assertions.Expect((await PageAsync()).Locator("html")).ToHaveAttributeAsync("lang", new System.Text.RegularExpressions.Regex("^de(-|$)"));

    public async Task ExpectNoAccessDeniedAsync() => await Assertions.Expect(await PageAsync()).Not.ToHaveURLAsync(AccessDenied);

    private static readonly System.Text.RegularExpressions.Regex AccessDenied = new("/account/access-denied");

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

    public bool HasUser(string userName) => _users.ContainsKey(userName);

    /// <summary>The app's text for <paramref name="key"/> in the browser's UI language, as the page shows it.</summary>
    public string Text(string key, params object[] args)
    {
        var text = Texts.GetString(key, Culture) ?? throw new ArgumentException($"No text \"{key}\".");
        return args.Length == 0 ? text : string.Format(Culture, text, args);
    }

    /// <summary>The app's text for <paramref name="key"/> in <paramref name="culture"/>, e.g. after the user switched the language.</summary>
    public static string TextIn(string culture, string key) =>
        Texts.GetString(key, System.Globalization.CultureInfo.GetCultureInfo(culture)) ?? throw new ArgumentException($"No text \"{key}\".");

    private static readonly System.Resources.ResourceManager Texts = new("Slotter.Resources.AppStrings", typeof(Slotter.Resources.AppStrings).Assembly);

    /// <summary>Role <paramref name="name"/> without permissions, created unless a step created it.</summary>
    public async Task<string> RoleAsync(string name) =>
        _namedRoles.TryGetValue(name, out var id) ? id : await CreateRoleAsync(name, []);

    /// <summary>The entry a scenario means with "it", e.g. the role or resource it arranged last.</summary>
    public string? Subject { get; set; }

    /// <summary>Id of a role created by <see cref="CreateRoleAsync"/>.</summary>
    public string RoleId(string name) =>
        _namedRoles.TryGetValue(name, out var id) ? id : throw new InvalidOperationException($"Role \"{name}\" was not created by a step.");

    private readonly Dictionary<string, string> _namedRoles = new();

    /// <summary>Whether a step created role <paramref name="name"/>.</summary>
    public bool HasRole(string name) => _namedRoles.ContainsKey(name);

    /// <summary>Creates role <paramref name="name"/> with <paramref name="permissions"/> and <paramref name="members"/> (created if needed).</summary>
    public async Task<string> CreateRoleAsync(string name, IReadOnlyCollection<string> permissions, params string[] members)
    {
        var admin = await AdminAsync();
        var actor = Actor;
        using var scope = Server.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
        var role = await roles.SaveAsync(admin, null, name, permissions);
        Check(role.Succeeded, $"create role {name}");
        foreach (var member in members)
        {
            if (!HasUser(member))
            {
                await CreateUserAsync(member, []);
            }

            Check((await roles.AddMemberAsync(admin, role.Id!, User(member).Id)).Succeeded, $"add {member} to {name}");
        }

        // Members are arranged data, not the user who acts.
        Actor = actor;
        return _namedRoles[name] = role.Id!;
    }

    /// <summary>Sets first and last name of <paramref name="userName"/>.</summary>
    public Task SetNameAsync(string userName, string firstName, string lastName) =>
        UpdateUserAsync(userName, user => (user.FirstName, user.LastName) = (firstName, lastName));

    /// <summary>Changes the stored account <paramref name="userName"/>.</summary>
    public async Task UpdateUserAsync(string userName, Action<ApplicationUser> change)
    {
        using var scope = Server.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByNameAsync(userName) ?? throw new InvalidOperationException($"No user {userName}.");
        change(user);
        Check((await users.UpdateAsync(user)).Succeeded, $"update {userName}");
    }

    /// <summary>Sets or clears the preferred language of <paramref name="userName"/>, also in the app's cache.</summary>
    public async Task SetPreferredCultureAsync(string userName, string? culture)
    {
        await UpdateUserAsync(userName, user => user.PreferredCulture = culture);
        Server.Services.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>()
            .Remove(Slotter.Localization.PreferredCultures.CacheKey(User(userName).Id));
    }

    /// <summary>The stored preferred language of the account with user name or email <paramref name="name"/> or <c>{name}@example.org</c>.</summary>
    public async Task<string?> PreferredCultureAsync(string name)
    {
        await using var db = await DbAsync();
        return await db.Users.Where(u => u.UserName == name || u.Email == name || u.Email == name + "@example.org")
            .Select(u => u.PreferredCulture).SingleAsync();
    }

    /// <summary>Culture of a language as the specs name it: "English" or "German".</summary>
    public static string CultureOf(string language) => language switch
    {
        "English" => "en",
        "German" => "de",
        _ => throw new ArgumentException($"Unknown language \"{language}\"."),
    };

    /// <summary>Adds <paramref name="userName"/> to role <paramref name="role"/> created by <see cref="CreateRoleAsync"/>.</summary>
    public async Task AddToRoleAsync(string userName, string role)
    {
        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
        Check((await roles.AddMemberAsync(admin, RoleId(role), User(userName).Id)).Succeeded, $"add {userName} to {role}");
    }

    private readonly Dictionary<string, int> _groups = new();
    private readonly Dictionary<string, int> _options = new();

    /// <summary>Group of resources whose step names none.</summary>
    public const string DefaultGroup = "General";

    /// <summary>The group <see cref="DefaultGroup"/>.</summary>
    public Task<int> GroupAsync() => GroupAsync(DefaultGroup);

    /// <summary>Resource group <paramref name="name"/> with the standard defaults and opening hours "Lab", created on first use.</summary>
    public async Task<int> GroupAsync(string name)
    {
        if (_groups.TryGetValue(name, out var id))
        {
            return id;
        }

        var admin = await AdminAsync();
        var group = await NewGroupAsync(name);
        using var scope = Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ResourceGroupService>().SaveAsync(admin, group);
        Check(result.Succeeded, $"create group {name}");
        return _groups[name] = result.Id!.Value;
    }

    /// <summary>A new group <paramref name="name"/>, bookable by all signed-in users, with opening hours "Lab".</summary>
    public async Task<ResourceGroup> NewGroupAsync(string name) =>
        new() { Name = name, DefaultScheduleId = await ScheduleAsync(), Defaults = { BookableByAll = true } };

    /// <summary>Resource option <paramref name="name"/> with the values "Standard" and "Premium" (+2.00 per hour), created on first use.</summary>
    public Task<int> OptionAsync(string name) =>
        OptionAsync(name,
            new ResourceOptionValue { Name = "Standard", Price = 0m, PriceMode = PriceMode.Adds },
            new ResourceOptionValue { Name = "Premium", Price = 2m, PriceMode = PriceMode.Adds });

    /// <summary>Id of option <paramref name="name"/> if a step created it, otherwise null.</summary>
    public int? Option(string name) => _options.TryGetValue(name, out var id) ? id : null;

    /// <summary>Resource option <paramref name="name"/> with <paramref name="values"/>, created on first use.</summary>
    public async Task<int> OptionAsync(string name, params ResourceOptionValue[] values)
    {
        if (_options.TryGetValue(name, out var id))
        {
            return id;
        }

        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        var option = new ResourceOption { Name = name, Values = [.. values] };
        var result = await scope.ServiceProvider.GetRequiredService<ResourceOptionService>().SaveAsync(admin, option);
        Check(result.Succeeded, $"create option {name}: {string.Join(", ", result.Errors.Select(e => e.Code))}");
        return _options[name] = result.Id!.Value;
    }

    /// <summary>Account that arranges the data and is the only member of <c>Administrator</c>.</summary>
    public const string AdminName = "setup-admin";

    /// <summary>
    /// Blocks <paramref name="resources"/> from <paramref name="start"/> to <paramref name="end"/> (local times; null = until further notice)
    /// for <paramref name="instances"/> (null = all); conflicting bookings are kept. A start in the past is
    /// arranged with the clock set back.
    /// </summary>
    public async Task<int> CreateBlockedTimeAsync(IReadOnlyList<string> resources, DateTime start, DateTime? end, string reason, int? instances = null)
    {
        var admin = await AdminAsync();
        var input = new Slotter.BlockedTimes.BlockedTimeInput(resources.Select(Resource).ToList(), start, end, instances, reason);
        int? id = null;
        await Server.AtAsync(Earlier(start), async () =>
        {
            using var scope = Server.Services.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<Slotter.BlockedTimes.BlockedTimeService>().SaveAsync(admin, null, null, input);
            Check(result.Succeeded, $"block {string.Join(", ", resources)}: {string.Join(", ", result.Problems.Select(p => p.Code))}");
            id = result.Id;
        });
        return id!.Value;
    }

    /// <summary>Event <paramref name="name"/> that blocks <paramref name="resource"/>; a start in the past is arranged with the clock set back.</summary>
    public async Task<int> CreateEventAsync(string name, string resource, DateTime start, DateTime end) =>
        await CreateEventAsync(new Slotter.Events.EventInput(name, null, start, end, null, null, await AdminIdAsync(),
            [new Slotter.Events.EventResourceInput(Resource(resource), Slotter.Events.EventResourceMode.Block, null)]));

    /// <summary>Saves a new event as the administrator; a start in the past is arranged with the clock set back.</summary>
    public async Task<int> CreateEventAsync(Slotter.Events.EventInput input)
    {
        var admin = await AdminAsync();
        int? id = null;
        await Server.AtAsync(Earlier(input.Start), async () =>
        {
            using var scope = Server.Services.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<Slotter.Events.EventService>().SaveAsync(admin, null, null, input, null);
            Check(result.Succeeded, $"create event {input.Name}: {string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Detail}"))}");
            id = result.Id;
        });
        return id!.Value;
    }

    /// <summary>Replaces the values of event <paramref name="id"/> with <paramref name="input"/>, as the administrator.</summary>
    public async Task ChangeEventAsync(int id, Slotter.Events.EventInput input)
    {
        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<Slotter.Events.EventService>();
        var current = await service.GetAsync(admin, id);
        var result = await service.SaveAsync(admin, id, current!.ChangedAt, input, null);
        Check(result.Succeeded, $"change event {input.Name}: {string.Join(", ", result.Problems.Select(p => p.Code))}");
    }

    /// <summary>Cancels event <paramref name="id"/> with <paramref name="reason"/>, as the administrator.</summary>
    public async Task CancelEventAsync(int id, string reason)
    {
        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<Slotter.Events.EventService>();
        var current = await service.GetAsync(admin, id);
        var result = await service.CancelAsync(admin, id, current!.ChangedAt, reason);
        Check(result.Succeeded, $"cancel event {current.Name}: {string.Join(", ", result.Problems.Select(p => p.Code))}");
    }

    /// <summary>Registers <paramref name="userName"/> for event <paramref name="id"/> without answers.</summary>
    public async Task RegisterAsync(string userName, int id)
    {
        using var scope = Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<Slotter.Events.EventRegistrationService>()
            .RegisterAsync(AccessControlFixture.Principal(User(userName)), id, new Dictionary<string, string?>(), false);
        Check(result.Succeeded, $"register {userName}: {string.Join(", ", result.Problems.Select(p => p.Code))}");
    }

    /// <summary>Puts <paramref name="userName"/> on the waiting list of event <paramref name="id"/> without answers.</summary>
    public async Task JoinWaitingListAsync(string userName, int id)
    {
        using var scope = Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<Slotter.Events.EventRegistrationService>()
            .JoinWaitingListAsync(AccessControlFixture.Principal(User(userName)), id, new Dictionary<string, string?>(), false);
        Check(result.Succeeded, $"join waiting list {userName}: {string.Join(", ", result.Problems.Select(p => p.Code))}");
    }

    /// <summary>Id of <see cref="AdminName"/>, created on first use.</summary>
    public async Task<string> AdminIdAsync()
    {
        await AdminAsync();
        return _admin!.Id;
    }

    /// <summary>The local time <paramref name="offset"/> days from the app's today at <paramref name="hour"/>:<paramref name="minute"/>.</summary>
    public DateTime Day(int offset, int hour, int minute = 0) => Server.Today.AddDays(offset).AddHours(hour).AddMinutes(minute);

    /// <summary>The local time <paramref name="minutes"/> before the clock's fixed now (today 09:00).</summary>
    public DateTime MinutesAgo(int minutes) => Day(0, 9).AddMinutes(-minutes);

    /// <summary>The interval as the app shows it in the UI language.</summary>
    public string Period(DateTime start, DateTime end) => InUiCulture(() => BookingFormat.Interval(start, end));

    /// <summary>The interval as booking lists show it in the UI language.</summary>
    public string ShortPeriod(DateTime start, DateTime end) => InUiCulture(() => BookingFormat.ShortInterval(start, end));

    /// <summary>Runs <paramref name="format"/> with the browser's UI culture, for app formatters that read the current culture.</summary>
    public string InUiCulture(Func<string> format)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = Culture;
        try
        {
            return format();
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    /// <summary>Types the date of <paramref name="at"/> into the date picker labelled with resx key <paramref name="label"/>.</summary>
    public async Task SetDateAsync(IPage page, string label, DateTime at)
    {
        var date = page.GetByLabel(Text(label));
        await date.FillAsync(at.ToString("d", Culture));
        await date.PressAsync("Tab");
    }

    /// <summary>Types <paramref name="at"/> into a date and a time picker, labelled with resx keys.</summary>
    public async Task SetDateTimeAsync(IPage page, string dateLabel, string timeLabel, DateTime at)
    {
        await SetDateAsync(page, dateLabel, at);
        var time = page.GetByLabel(Text(timeLabel));
        await time.FillAsync(at.ToString("HH:mm"));
        await time.PressAsync("Tab");
    }

    /// <summary>The panel that lists bookings in conflict with a blocked time or an event.</summary>
    public static ILocator Conflicts(IPage page) => page.GetByTestId("conflicts");

    /// <summary>The status messages shown on the page; with <paramref name="area"/> only those of that area (e.g. "calendar").</summary>
    public static ILocator StatusMessages(IPage page, string? area = null) =>
        page.Locator(area is null ? "[data-testid='status-area'] .mud-alert" : $"[data-testid='status-area'][data-area='{area}'] .mud-alert");

    /// <summary>Saves <paramref name="announcement"/> as the administrator.</summary>
    public async Task<int> CreateAnnouncementAsync(Slotter.Announcements.Announcement announcement)
    {
        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<Slotter.Announcements.AnnouncementService>().SaveAsync(admin, announcement);
        Check(result.Succeeded, $"create announcement {announcement.Title}");
        return result.Id!.Value;
    }

    /// <summary>Records <paramref name="record"/> in the event log as if it happened at <paramref name="local"/>.</summary>
    public async Task RecordEventAsync(DateTime local, Slotter.EventLog.EventRecord record) =>
        await Server.AtAsync(local, async () =>
        {
            using var scope = Server.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<Slotter.EventLog.IEventRecorder>().RecordAsync(record);
        });

    /// <summary>Replaces the permissions of role <paramref name="name"/>, as the administrator.</summary>
    public async Task SetRolePermissionsAsync(string name, IReadOnlyCollection<string> permissions)
    {
        using var scope = Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<RoleService>().SaveAsync(await AdminAsync(), RoleId(name), name, permissions);
        Check(result.Succeeded, $"change role {name}");
    }

    /// <summary>Adds <paramref name="userName"/> to <paramref name="role"/> on behalf of <paramref name="actor"/>.</summary>
    public async Task AddToRoleAsAsync(string actor, string userName, string role)
    {
        using var scope = Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<RoleService>()
            .AddMemberAsync(AccessControlFixture.Principal(User(actor)), RoleId(role), User(userName).Id);
        Check(result.Succeeded, $"{actor} adds {userName} to {role}");
    }

    /// <summary>Today 09:00, or a day before <paramref name="start"/> if that is earlier.</summary>
    private DateTime Earlier(DateTime start)
    {
        var now = Server.Today.AddHours(9);
        return start < now ? start.AddDays(-1) : now;
    }

    /// <summary>Arranges the default data of a capability before a step opens <c>path</c>; set by the capability's steps.</summary>
    public Func<string, Task>? BeforeOpen { get; set; }

    /// <summary>The error text MudBlazor shows under the form field <paramref name="field"/>.</summary>
    public static ILocator FieldError(IPage page, ILocator field) =>
        page.Locator(".mud-input-control").Filter(new() { Has = field }).Locator(".mud-input-helper-text.mud-input-error");

    /// <summary>Accounts steps create as a side effect: the data arranger, acting users, role members and resource owners.</summary>
    public bool IsIncidental(string userName) =>
        userName == AdminName || userName == Actor || userName == SignedIn || System.Text.RegularExpressions.Regex.IsMatch(userName, "^(member\\d+|authorized|jdoe|user)$");

    /// <summary>Makes <see cref="AdminName"/> the user who acts.</summary>
    public async Task ActAsAdministratorAsync()
    {
        await AdminAsync();
        Actor = AdminName;
    }

    /// <summary>
    /// Signs in the user the scenario means with "the user"; if no step named one, <see cref="AccountSteps.DefaultUser"/> with every
    /// permission.
    /// </summary>
    public async Task<IPage> ActAsync()
    {
        if (Actor is null)
        {
            await EnsureUserAsync(Steps.AccountSteps.DefaultUser, [.. Permissions.All]);
        }

        await SignInAsync(Actor!);
        return await PageAsync();
    }

    /// <summary>Creates <paramref name="userName"/> with <paramref name="permissions"/> unless a step created it already.</summary>
    public async Task EnsureUserAsync(string userName, params string[] permissions)
    {
        if (!HasUser(userName))
        {
            await CreateUserAsync(userName, permissions);
        }

        Actor = userName;
    }

    /// <summary>Signs <paramref name="userName"/> in through the login page unless already signed in; signs out another user first.</summary>
    public async Task SignInAsync(string userName)
    {
        Actor = userName;
        if (SignedIn == userName)
        {
            return;
        }

        var page = await PageAsync();
        await _context!.ClearCookiesAsync();
        await page.GotoAsync("/account/login");
        await SubmitLoginAsync(userName);
        await Assertions.Expect(page).Not.ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/account/login"));
    }

    /// <summary>Fills and submits the login form on the current page; by field name, so it works in every UI language.</summary>
    public async Task SubmitLoginAsync(string userName)
    {
        var page = await PageAsync();
        var form = page.Locator("form").Filter(new() { Has = page.Locator("input[name='Input.UserName']") });
        await form.Locator("input[name='Input.UserName']").FillAsync(userName);
        await form.Locator("input[name='Input.Password']").FillAsync(Password);
        await form.Locator("button[type='submit']").ClickAsync();
        SignedIn = userName;
    }

    /// <summary>
    /// Opens a new browser context in <paramref name="locale"/> and signs the same user in again. The account's preferred language
    /// wins over the browser's, so it is set to the locale's language as well.
    /// </summary>
    public async Task SwitchLocaleAsync(string locale)
    {
        var user = SignedIn;
        if (_context is not null)
        {
            await _context.DisposeAsync();
        }

        _context = null;
        _page = null;
        SignedIn = null;
        Locale = locale;
        if (user is not null)
        {
            await SetPreferredCultureAsync(user, new System.Globalization.CultureInfo(locale).TwoLetterISOLanguageName);
            await SignInAsync(user);
        }
    }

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
    /// <param name="act">False arranges an account without making it the user who acts.</param>
    public async Task<ApplicationUser> CreateUserAsync(string userName, IReadOnlyCollection<string> permissions, bool act = true)
    {
        // The first account becomes administrator; create the setup account first.
        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = userName, Email = $"{userName}@example.org", EmailConfirmed = true };
        Check((await users.CreateAsync(user, Password)).Succeeded, $"create user {userName}");
        _users[userName] = user;
        if (act)
        {
            Actor = userName;
        }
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

    /// <summary>Makes account <paramref name="userName"/>, created through the app rather than by a step, known to the driver.</summary>
    public async Task AddExistingUserAsync(string userName)
    {
        await using var db = await DbAsync();
        _users[userName] = await db.Users.AsNoTracking().SingleAsync(u => u.UserName == userName);
    }

    /// <summary>
    /// The permission constant for a name as the specs write it, e.g. "book resources" or "View bookings": the permission whose English
    /// UI name it is, ignoring case.
    /// </summary>
    public static string Permission(string name) =>
        Permissions.All.SingleOrDefault(p => TextIn("en", $"Permission_{p}").Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"Unknown permission \"{name}\".");

    /// <summary>
    /// Creates resource <paramref name="name"/> in group <see cref="DefaultGroup"/> unless <paramref name="configure"/> sets a group. It
    /// overrides 1 instance, 30-minute slots, 5.00 per hour and opening hours "Lab" (Monday–Friday 12:00–18:00).
    /// </summary>
    /// <remarks>
    /// With <paramref name="accessFor"/> only these users (through the role of <see cref="CreateUserAsync"/>) may book it; an empty list
    /// leaves only a role "{name} access" without members.
    /// </remarks>
    public async Task<int> CreateResourceAsync(string name, IReadOnlyCollection<string>? accessFor = null, IReadOnlyCollection<string>? accessRoles = null,
        Action<Resource>? configure = null)
    {
        if (_resources.TryGetValue(name, out var existing))
        {
            return existing;
        }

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

            roles.AddRange(roleIds.Select(id => new ResourceRole { RoleId = id, }));
        }

        roles.AddRange((accessRoles ?? []).Select(r => new ResourceRole { RoleId = RoleId(r), }));

        var resource = new Resource
        {
            Name = name,
            Price = 5m,
            Instances = 1,
            SlotMinutes = 30,
            DefaultScheduleId = await ScheduleAsync(),
            BookableByAll = accessFor is null && accessRoles is null,
            OwnAccessRoles = roles,
        };
        configure?.Invoke(resource);
        // Created only when no step chose a group, so that group lists show only the groups a scenario names.
        resource.GroupId ??= await GroupAsync();
        return await SaveResourceAsync(scope, admin, resource);
    }

    /// <summary>
    /// Saves a new resource. "With n instances" (<see cref="Resource.Instances"/> above 1) arranges a set with the members
    /// "&lt;name&gt; 1" … "&lt;name&gt; n".
    /// </summary>
    private async Task<int> SaveResourceAsync(IServiceScope scope, System.Security.Claims.ClaimsPrincipal admin, Resource resource)
    {
        var service = scope.ServiceProvider.GetRequiredService<ResourceService>();
        var instances = resource.Instances;
        if (instances > 1)
        {
            resource.Kind = ResourceKind.Set;
        }

        var result = await service.SaveAsync(admin, resource);
        Check(result.Succeeded, $"create resource {resource.Name}: {string.Join(", ", result.Errors.Select(e => e.Code))}");
        var id = _resources[resource.Name] = result.Id!.Value;
        for (var i = 1; i <= instances && instances > 1; i++)
        {
            await CreateMemberAsync($"{resource.Name} {i}", resource.Name);
        }

        return id;
    }

    /// <summary>Creates the set <paramref name="name"/> (settings as <see cref="CreateResourceAsync"/>) with the given members.</summary>
    public async Task<int> CreateSetAsync(string name, IEnumerable<string> members, Action<Resource>? configure = null)
    {
        var id = await CreateResourceAsync(name, configure: r =>
        {
            configure?.Invoke(r);
            r.Kind = ResourceKind.Set;
        });
        foreach (var member in members)
        {
            await CreateMemberAsync(member, name);
        }

        return id;
    }

    /// <summary>Creates the member <paramref name="name"/> of the set <paramref name="set"/>.</summary>
    public async Task<int> CreateMemberAsync(string name, string set)
    {
        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ResourceService>()
            .SaveAsync(admin, new Resource { Name = name, Kind = ResourceKind.Member, SetId = Resource(set) });
        Check(result.Succeeded, $"create member {name}: {string.Join(", ", result.Errors.Select(e => e.Code))}");
        return _resources[name] = result.Id!.Value;
    }

    /// <summary>
    /// Creates resource <paramref name="name"/> in group <paramref name="groupId"/>; it takes every setting from the group except those
    /// <paramref name="configure"/> sets.
    /// </summary>
    public async Task<int> CreateResourceInGroupAsync(string name, int groupId, Action<Resource>? configure = null)
    {
        var admin = await AdminAsync();
        var resource = new Resource { Name = name, GroupId = groupId };
        configure?.Invoke(resource);
        using var scope = Server.Services.CreateScope();
        return await SaveResourceAsync(scope, admin, resource);
    }

    /// <summary>
    /// Books <paramref name="resource"/> for <paramref name="userName"/> from <paramref name="start"/> to <paramref name="end"/> (local times),
    /// booked by <paramref name="bookedBy"/> (default: the user), with the option values <paramref name="valueIds"/>.
    /// </summary>
    public async Task<int> BookAsync(string userName, string resource, DateTime start, DateTime end, string? bookedBy = null,
        string? note = null, IReadOnlyList<int>? valueIds = null)
    {
        using var scope = Server.Services.CreateScope();
        var request = new BookingRequest(User(userName).Id, start, end, Resource(resource), valueIds ?? [], note);
        var booker = bookedBy is null ? User(userName) : User(bookedBy);
        // A booking in the past is arranged with the clock set back.
        BookingResult? result = null;
        await Server.AtAsync(Earlier(start), async () =>
            result = await scope.ServiceProvider.GetRequiredService<BookingService>().CreateAsync(AccessControlFixture.Principal(booker), request));
        Check(result!.Succeeded, $"book {resource}: {string.Join(", ", result.Problems)}");
        LastBookingId = result.Id!.Value;
        return LastBookingId.Value;
    }

    /// <summary>The next booking gets ID <paramref name="id"/>; IDs of later bookings follow it.</summary>
    public async Task SetNextBookingIdAsync(int id)
    {
        using var scope = Server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Slotter.Data.ApplicationDbContext>();
        await db.Database.ExecuteSqlAsync($"SELECT setval(pg_get_serial_sequence('\"Bookings\"', 'Id'), {id}, false)");
    }

    /// <summary>Cancels booking <paramref name="id"/>, as the administrator.</summary>
    public async Task CancelBookingAsync(int id)
    {
        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<BookingService>().CancelAsync(admin, id);
        Check(result.Succeeded, $"cancel booking {id}: {string.Join(", ", result.Problems)}");
    }

    /// <summary>Replaces the note of booking <paramref name="id"/>, as the administrator.</summary>
    public async Task ChangeBookingNoteAsync(int id, string note)
    {
        var admin = await AdminAsync();
        using var scope = Server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Slotter.Data.ApplicationDbContext>();
        var booking = await db.Bookings.Include(b => b.Values).AsNoTracking().SingleAsync(b => b.Id == id);
        var request = new BookingRequest(booking.UserId!, booking.Start, booking.End, booking.ResourceId,
            booking.Values.Where(v => v.ValueId != null).Select(v => v.ValueId!.Value).ToList(), note);
        var result = await scope.ServiceProvider.GetRequiredService<BookingService>().ChangeAsync(admin, id, null, request);
        Check(result.Succeeded, $"change booking {id}: {string.Join(", ", result.Problems)}");
    }

    /// <summary>Id of the role <see cref="CreateUserAsync"/> created for <paramref name="userName"/>.</summary>
    public string UserRoleId(string userName) =>
        _roles.TryGetValue(userName, out var id) ? id : throw new InvalidOperationException($"\"{userName}\" has no role.");

    private readonly Dictionary<string, int> _schedules = new();

    /// <summary>Id of opening hours created by a step.</summary>
    public int Schedule(string name) =>
        _schedules.TryGetValue(name, out var id) ? id : throw new InvalidOperationException($"Opening hours \"{name}\" were not created by a step.");

    /// <summary>Creates opening hours <paramref name="schedule"/>; the parent is given by name.</summary>
    public async Task<int> CreateScheduleAsync(OpeningHoursSchedule schedule, string? parent = null)
    {
        schedule.ParentScheduleId = parent is null ? null : Schedule(parent);
        using var scope = Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OpeningHoursService>().SaveAsync(await AdminAsync(), schedule);
        Check(result.Succeeded, $"create opening hours {schedule.Name}");
        return _schedules[schedule.Name] = result.Id!.Value;
    }

    /// <summary>Opening hours "Lab", the default of resources: Monday–Friday 12:00–18:00, created on first use unless a step created "Lab".</summary>
    public async Task<int> ScheduleAsync()
    {
        if (_schedules.TryGetValue("Lab", out var id))
        {
            return id;
        }

        var schedule = new OpeningHoursSchedule { Name = "Lab" };
        for (var day = DayOfWeek.Monday; day <= DayOfWeek.Friday; day++)
        {
            schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 12 * 60, EndMinute = 18 * 60 });
        }

        return await CreateScheduleAsync(schedule);
    }

    /// <summary>The administrator that arranges the data, as signed-in principal for service calls.</summary>
    public Task<ClaimsPrincipal> AdministratorAsync() => AdminAsync();

    /// <summary><paramref name="userName"/> as signed-in principal for service calls.</summary>
    public ClaimsPrincipal Principal(string userName) => AccessControlFixture.Principal(User(userName));

    /// <summary>Runs <paramref name="action"/> with service <typeparamref name="T"/> of a new scope of the app.</summary>
    public async Task<TResult> WithAsync<T, TResult>(Func<T, Task<TResult>> action) where T : notnull
    {
        using var scope = Server.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<T>());
    }

    /// <summary>Credits <paramref name="amount"/> to the wallet of <paramref name="userName"/> as the administrator.</summary>
    public async Task CreditWalletAsync(string userName, decimal amount)
    {
        var admin = await AdminAsync();
        var result = await WithAsync<Slotter.Wallets.WalletService, Slotter.Wallets.WalletResult>(s =>
            s.CreditAsync(admin, User(userName).Id, amount, "Cash top-up"));
        Check(result.Succeeded, $"credit wallet of {userName}");
    }

    /// <summary>A new database context of the app; the caller disposes it.</summary>
    public Task<ApplicationDbContext> DbAsync() =>
        Server.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();

    /// <summary>Account "setup-admin" that arranges the data; as first account it becomes administrator.</summary>
    public async Task<ClaimsPrincipal> AdminAsync()
    {
        if (_admin is null)
        {
            using var scope = Server.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var admin = new ApplicationUser { UserName = AdminName, Email = $"{AdminName}@example.org", EmailConfirmed = true };
            Check((await users.CreateAsync(admin, Password)).Succeeded, "create setup-admin");
            _users[AdminName] = admin;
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

        if (_server is not null)
        {
            await _server.DisposeAsync();
        }
    }
}
