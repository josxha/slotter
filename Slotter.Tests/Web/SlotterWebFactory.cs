using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Slotter.Data;
using Slotter.Tests.Data;

namespace Slotter.Tests.Web;

/// <summary>
/// The application in environment "Testing" with its own test database (see <see cref="TestDatabase"/>) and log files in a
/// temporary directory; both are removed on dispose. <paramref name="settings"/> are applied as configuration on top.
/// </summary>
public class SlotterWebFactory(IReadOnlyDictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    protected string Directory { get; } = Path.Combine(Path.GetTempPath(), $"slotter-web-{Guid.NewGuid():N}");

    /// <summary>Stores of the query cache; checked on dispose like in <see cref="Authorization.AccessControlFixture"/>.</summary>
    public QueryCacheProbe Cache { get; } = new();

    private readonly TestDatabase _database = TestDatabase.Create();

    private IHost? _host;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        System.IO.Directory.CreateDirectory(Directory);
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _database.ConnectionString);
        builder.UseSetting("Serilog:WriteTo:1:Args:path", Path.Combine(Directory, "logs", "slotter-.json"));
        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            // The library registers its settings once as an instance; record events on it.
            if (services.LastOrDefault(d => d.ServiceType == typeof(IOptions<EFCoreSecondLevelCacheSettings>))?.ImplementationInstance
                is IOptions<EFCoreSecondLevelCacheSettings> cache)
            {
                cache.Value.EnableLogging = true;
                cache.Value.CacheableEvent = Cache.Record;
            }
        });
    }

    protected override IHost CreateHost(IHostBuilder builder) => _host = base.CreateHost(builder);

    private void AssertOnlyCatalogCached()
    {
        if (_host is not { } host)
        {
            return;
        }

        _host = null;
        using var scope = host.Services.CreateScope();
        Cache.AssertOnlyCatalogCached(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Model);
    }

    /// <summary>A client that does not follow redirects, so tests can assert them.</summary>
    public HttpClient Client() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });

    // DisposeAsync disposes the host before it calls Dispose(bool), so both check first.
    public override ValueTask DisposeAsync()
    {
        AssertOnlyCatalogCached();
        return base.DisposeAsync();
    }

    protected override void Dispose(bool disposing)
    {
        AssertOnlyCatalogCached();
        base.Dispose(disposing);
        if (disposing)
        {
            _database.Dispose();
        }

        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort; the log file may still be held briefly.
        }
    }
}
