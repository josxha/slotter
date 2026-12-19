using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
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

    /// <summary>Connection string of the test database, e.g. to start a second instance on the same data.</summary>
    public string ConnectionString => _database.ConnectionString;

    private IHost? _host;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        System.IO.Directory.CreateDirectory(Directory);
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _database.ConnectionString);
        builder.UseSetting("Serilog:WriteTo:1:Args:path", Path.Combine(Directory, "logs", "slotter-.json"));
        builder.UseSetting("Backups:Directory", Path.Combine(Directory, "backups"));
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

    /// <summary>
    /// Creates account <paramref name="userName"/> (password "Secret-123", email <c>{userName}@example.org</c>) with a role
    /// that holds <paramref name="permissions"/>.
    /// </summary>
    public async Task<ApplicationUser> CreateUserAsync(string userName, params string[] permissions)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var user = new ApplicationUser { UserName = userName, Email = $"{userName}@example.org", EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, UserPassword)).Succeeded);
        var role = new IdentityRole(userName + "-role");
        Assert.True((await roles.CreateAsync(role)).Succeeded);
        foreach (var permission in permissions)
        {
            Assert.True((await roles.AddClaimAsync(role, new Claim(Permissions.ClaimType, permission))).Succeeded);
        }

        Assert.True((await users.AddToRoleAsync(user, role.Name!)).Succeeded);
        return user;
    }

    /// <summary>The password of accounts from <see cref="CreateUserAsync"/>.</summary>
    public const string UserPassword = "Secret-123";

    /// <summary>A <see cref="Client"/> signed in as a new account from <see cref="CreateUserAsync"/>.</summary>
    public async Task<HttpClient> SignedInClientAsync(string userName, params string[] permissions)
    {
        await CreateUserAsync(userName, permissions);
        var client = Client();
        await SignInAsync(client, userName);
        return client;
    }

    /// <summary>Posts the sign-in form on <paramref name="client"/> and checks that it redirects; returns the response.</summary>
    public static async Task<HttpResponseMessage> SignInAsync(HttpClient client, string userName, string password = UserPassword)
    {
        var login = await client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = userName, ["Input.Password"] = password });
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return login;
    }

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
