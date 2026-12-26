using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Email;
using Slotter.Tests.Web;
using Slotter.Users;
using static Slotter.Tests.Authorization.AccessControlFixture;

namespace Slotter.AcceptanceTests.Support;

/// <summary>
/// Slotter on Kestrel at a free local port with its own test database (see <see cref="SlotterWebFactory"/>), so a browser can open it.
/// The clock stands still at <see cref="Today"/> 09:00 local time.
/// </summary>
public sealed class SlotterServer : SlotterWebFactory
{
    /// <summary>Default time zone of an installation (<c>OpeningHours:TimeZone</c>); <see cref="ManualTimeProvider.SetLocal"/> uses it too.</summary>
    public const string TimeZone = "Europe/Berlin";

    private readonly ManualTimeProvider _time = new();
    private readonly CircuitTracker _circuits = new();

    /// <param name="settings">Configuration on top of the defaults, e.g. <c>App:Currency</c>.</param>
    private readonly bool _smtp;
    private readonly bool _oidc;

    /// <param name="smtp">Keep the app's SMTP service, e.g. to test failed delivery; <see cref="Emails"/> then stays empty.</param>
    /// <param name="oidc">Register <see cref="Oidc"/> as the OIDC provider.</param>
    public SlotterServer(IReadOnlyDictionary<string, string> settings, bool smtp = false, bool oidc = false) : base(Settings(settings))
    {
        (_smtp, _oidc) = (smtp, oidc);
        _time.SetLocal(Today.AddHours(9));
        UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        StartServer();
        // Account pages send some emails after the response; reading Emails.Sent waits for them.
        Emails.Pending = Services.GetRequiredService<BackgroundEmailQueue>().WhenIdleAsync;
        BaseUrl = Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
    }

    /// <summary>
    /// Local date the app's clock shows: a fixed Monday in mid-month, so every run sees the same dates and the date picker shows no
    /// days of a neighbouring month with the same number.
    /// </summary>
    public DateTime Today { get; } = new(2030, 1, 14);

    /// <summary>Moves the clock to <paramref name="local"/>, e.g. so that a booking is running.</summary>
    public void SetLocal(DateTime local) => _time.SetLocal(local);

    /// <summary>Runs <paramref name="arrange"/> with the clock at <paramref name="local"/>, then sets it back to the time it showed.</summary>
    /// <remarks>
    /// Arranges data the app only accepts ahead of time, e.g. a blocked time that has ended by now. Open pages see the moved clock while
    /// <paramref name="arrange"/> runs, so arrange such data before the first page is opened.
    /// </remarks>
    public async Task AtAsync(DateTime local, Func<Task> arrange)
    {
        var before = _time.GetUtcNow();
        _time.SetLocal(local);
        try
        {
            await arrange();
        }
        finally
        {
            _time.Advance(before - _time.GetUtcNow());
        }
    }

    /// <summary>
    /// Waits until the account emails that pages queue after their response (<see cref="BackgroundEmailQueue"/>) are sent or have
    /// failed, so that their effects (sent messages, failure events) can be checked. Reading <see cref="Emails"/> waits by itself.
    /// </summary>
    public Task QueuedEmailsSentAsync() =>
        Services.GetRequiredService<BackgroundEmailQueue>().WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(30));

    /// <summary>Emails the app sent; set <see cref="FakeEmailService.Succeed"/> to false to let sending fail.</summary>
    public FakeEmailService Emails { get; } = new(new EmailOptions { Enabled = true });

    /// <summary>The OIDC provider stand-in: its claims are what the next sign-in through the provider returns.</summary>
    public Slotter.Tests.Authentication.OidcSignInFactory.TestProvider Oidc { get; } = new();

    /// <summary>The LDAP directory the app sees; LDAP sign-in is off unless a step sets <c>Ldap:Enabled</c>.</summary>
    public Slotter.Tests.Authentication.FakeLdapDirectory Ldap { get; } = new();

    /// <summary>User name whose account deletion fails in a deletion participant, e.g. to test that nothing is deleted.</summary>
    public string? FailDeletionOf { get; set; }

    private sealed class FailingDeletionParticipant(SlotterServer server) : IUserDeletionParticipant
    {
        public Task OnDeletingAsync(Slotter.Data.ApplicationDbContext db, Slotter.Data.ApplicationUser user, bool deleteOwnedData, CancellationToken ct) =>
            user.UserName == server.FailDeletionOf ? throw new InvalidOperationException("Test failure of a deletion participant.") : Task.CompletedTask;
    }

    /// <summary>
    /// Waits until the circuits of closed browser contexts are disposed, then stops the app. A circuit that is still running (e.g. a
    /// calendar refresh) while the app's services are disposed can make their disposal throw.
    /// </summary>
    public override async ValueTask DisposeAsync()
    {
        try
        {
            await _circuits.WhenNoneAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (TimeoutException)
        {
            // Stop anyway; the line tells a failed disposal apart from other teardown failures.
            Console.Error.WriteLine($"{_circuits.Open} circuit(s) still open 10 s after the browser context was closed.");
        }

        await base.DisposeAsync();
    }

    /// <summary>Counts the circuits whose services are not yet disposed.</summary>
    private sealed class CircuitTracker
    {
        private readonly Lock _lock = new();
        private int _open;
        private TaskCompletionSource _none = Completed();

        public int Open
        {
            get
            {
                lock (_lock)
                {
                    return _open;
                }
            }
        }

        public Task WhenNoneAsync()
        {
            lock (_lock)
            {
                return _none.Task;
            }
        }

        private void Opened()
        {
            lock (_lock)
            {
                if (_open++ == 0)
                {
                    _none = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                }
            }
        }

        private void Closed()
        {
            lock (_lock)
            {
                if (--_open == 0)
                {
                    _none.TrySetResult();
                }
            }
        }

        private static TaskCompletionSource Completed()
        {
            var none = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            none.SetResult();
            return none;
        }

        /// <summary>
        /// One per circuit, from the circuit's scope: disposed with the scope, after the circuit's components, so a closed circuit
        /// counts only once nothing of it runs anymore.
        /// </summary>
        public sealed class Handler(CircuitTracker tracker) : CircuitHandler, IDisposable
        {
            private bool _opened;

            public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
            {
                _opened = true;
                tracker.Opened();
                return Task.CompletedTask;
            }

            public void Dispose()
            {
                if (_opened)
                {
                    _opened = false;
                    tracker.Closed();
                }
            }
        }
    }

    private static Dictionary<string, string> Settings(IReadOnlyDictionary<string, string> settings)
    {
        var all = new Dictionary<string, string>
        {
            ["Serilog:MinimumLevel:Default"] = "Warning",
            // Email is on, but goes to Emails instead of an SMTP server.
            ["Email:Enabled"] = "true",
            ["Email:Host"] = "localhost",
            ["Email:FromAddress"] = "slotter@example.org",
            ["App:PublicUrl"] = "https://slotter.example.org",
        };
        foreach (var (key, value) in settings)
        {
            all[key] = value;
        }

        return all;
    }

    /// <summary>Address of the app, e.g. <c>http://127.0.0.1:41234</c>.</summary>
    public string BaseUrl { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        // Serves blazor.web.js, MudBlazor and the app's CSS from the build output, as in development.
        builder.UseStaticWebAssets();
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(_time);
            if (!_smtp)
            {
                services.AddSingleton<IEmailService>(Emails);
            }

            // A closed browser context ends its circuits at once instead of keeping them for a reconnect, see DisposeAsync.
            services.Configure<CircuitOptions>(o => o.DisconnectedCircuitMaxRetained = 0);
            services.AddSingleton(_circuits);
            services.AddScoped<CircuitHandler, CircuitTracker.Handler>();
            services.AddSingleton<IUserDeletionParticipant>(new FailingDeletionParticipant(this));
            services.AddSingleton<Slotter.Authentication.ILdapDirectory>(Ldap);
            if (_oidc)
            {
                Slotter.Tests.Authentication.OidcSignInFactory.AddTestProvider(services, Oidc);
            }

        });
    }
}
