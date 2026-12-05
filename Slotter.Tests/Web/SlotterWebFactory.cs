using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Slotter.Tests.Web;

/// <summary>
/// The application in environment "Testing" with a SQLite file database and log files in a temporary directory that is
/// removed on dispose. <paramref name="settings"/> are applied as configuration on top.
/// </summary>
public class SlotterWebFactory(IReadOnlyDictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    protected string Directory { get; } = Path.Combine(Path.GetTempPath(), $"slotter-web-{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        System.IO.Directory.CreateDirectory(Directory);
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"DataSource={Path.Combine(Directory, "app.db")};Pooling=false");
        builder.UseSetting("Serilog:WriteTo:1:Args:path", Path.Combine(Directory, "logs", "slotter-.json"));
        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(key, value);
        }
    }

    /// <summary>A client that does not follow redirects, so tests can assert them.</summary>
    public HttpClient Client() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort; SQLite or the log file may still hold a file briefly.
        }
    }
}
