using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authentication;
using Slotter.Data;
using Slotter.Roles;

namespace Slotter.Tests;

/// <summary>FR-016 through the real Identity sign-in pipeline with <see cref="AppSignInManager"/>.</summary>
public sealed class AppSignInManagerTests : IDisposable
{
    private const string Password = "Passw0rd!";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ServiceProvider services;

    public AppSignInManagerTests()
    {
        connection.Open();
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddDataProtection();
        collection.AddHttpContextAccessor();
        collection.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(connection));
        collection.AddDbContextFactory<ApplicationDbContext>(o => o.UseSqlite(connection), ServiceLifetime.Scoped);
        collection.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        collection.AddIdentityCore<ApplicationUser>(o => o.SignIn.RequireConfirmedAccount = true)
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager<AppSignInManager>()
            .AddDefaultTokenProviders();
        collection.AddScoped<AdministratorBootstrap>();
        services = collection.BuildServiceProvider();

        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.Migrate();
    }

    private async Task<(SignInManager<ApplicationUser> SignIn, ApplicationUser User)> PrepareAsync(
        IServiceScope scope, string name, bool confirmed = true, bool twoFactor = false)
    {
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = name, Email = name, EmailConfirmed = confirmed, TwoFactorEnabled = twoFactor };
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        return (scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>(), user);
    }

    /// <summary>Sets the request context. Must run in the test method itself: the accessor uses an AsyncLocal.</summary>
    private static IServiceScope Request(IServiceScope scope)
    {
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext =
            new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        return scope;
    }

    private bool IsAdministrator(string userId)
    {
        using var scope = services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().UserRoles
            .Any(ur => ur.UserId == userId && ur.RoleId == ApplicationRole.AdministratorId);
    }

    [Fact]
    public void SignInManager_IsAppSignInManager()
    {
        using var scope = services.CreateScope();
        Assert.IsType<AppSignInManager>(scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>());
    }

    [Fact]
    public async Task PasswordSignIn_FirstUserBecomesAdministrator_SecondDoesNot()
    {
        using var first = Request(services.CreateScope());
        var (signIn, e) = await PrepareAsync(first, "e@example.org");
        Assert.True((await signIn.PasswordSignInAsync(e, Password, false, false)).Succeeded);

        using var second = Request(services.CreateScope());
        var (signIn2, f) = await PrepareAsync(second, "f@example.org");
        Assert.True((await signIn2.PasswordSignInAsync(f, Password, false, false)).Succeeded);

        Assert.True(IsAdministrator(e.Id));
        Assert.False(IsAdministrator(f.Id));
    }

    [Fact]
    public async Task DirectSignIn_AsUsedForLdap_BecomesAdministrator()
    {
        using var scope = Request(services.CreateScope());
        var (signIn, user) = await PrepareAsync(scope, "ldapuser");

        await signIn.SignInAsync(user, isPersistent: false, authenticationMethod: "ldap");

        Assert.True(IsAdministrator(user.Id));
    }

    [Fact]
    public async Task SignInStoppedAtTwoFactor_DoesNotAssign()
    {
        using var scope = Request(services.CreateScope());
        var (signIn, user) = await PrepareAsync(scope, "2fa@example.org", twoFactor: true);
        await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().ResetAuthenticatorKeyAsync(user);

        var result = await signIn.PasswordSignInAsync(user, Password, false, false);

        Assert.True(result.RequiresTwoFactor);
        Assert.False(IsAdministrator(user.Id));
    }

    [Fact]
    public async Task UnconfirmedAccount_DoesNotAssign()
    {
        using var scope = Request(services.CreateScope());
        var (signIn, user) = await PrepareAsync(scope, "new@example.org", confirmed: false);

        var result = await signIn.PasswordSignInAsync(user, Password, false, false);

        Assert.True(result.IsNotAllowed);
        Assert.False(IsAdministrator(user.Id));
    }

    public void Dispose()
    {
        services.Dispose();
        connection.Dispose();
    }
}
