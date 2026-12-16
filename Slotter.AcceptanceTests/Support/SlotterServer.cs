using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Tests.Web;
using static Slotter.Tests.Authorization.AccessControlFixture;

namespace Slotter.AcceptanceTests.Support;

/// <summary>
/// Slotter on Kestrel at a free local port with its own test database (see <see cref="SlotterWebFactory"/>), so a browser can open it.
/// The clock stands still at <see cref="Today"/> 09:00 local time, the next Monday after the real date.
/// </summary>
public sealed class SlotterServer : SlotterWebFactory
{
    /// <summary>Default time zone of an installation (<c>OpeningHours:TimeZone</c>); <see cref="ManualTimeProvider.SetLocal"/> uses it too.</summary>
    public const string TimeZone = "Europe/Berlin";

    private readonly ManualTimeProvider _time = new();

    public SlotterServer() : base(new Dictionary<string, string> { ["Serilog:MinimumLevel:Default"] = "Warning" })
    {
        var today = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, TimeZone).Date;
        Today = today.AddDays(7 - ((int)today.DayOfWeek + 6) % 7);
        _time.SetLocal(Today.AddHours(9));
        UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        StartServer();
        BaseUrl = Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
    }

    /// <summary>Local date the app's clock shows; always a Monday.</summary>
    public DateTime Today { get; }

    /// <summary>Address of the app, e.g. <c>http://127.0.0.1:41234</c>.</summary>
    public string BaseUrl { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        // Serves blazor.web.js, MudBlazor and the app's CSS from the build output, as in development.
        builder.UseStaticWebAssets();
        builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_time));
    }
}
