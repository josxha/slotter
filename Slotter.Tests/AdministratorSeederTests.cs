using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;

namespace Slotter.Tests;

public sealed class AdministratorSeederTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _services;

    public AdministratorSeederTests()
    {
        _connection.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        services.Configure<AuthorizationSettings>(s => s.Administrators =
        [
            new AdministratorAccount { UserName = "jdoe", LoginMethod = LoginMethod.Ldap },
            new AdministratorAccount { UserName = "local@example.org", LoginMethod = LoginMethod.Password },
            new AdministratorAccount { UserName = "unconfirmed@example.org", LoginMethod = LoginMethod.Password },
            new AdministratorAccount { UserName = "wrongmethod", LoginMethod = LoginMethod.Ldap },
            new AdministratorAccount { UserName = "missing", LoginMethod = LoginMethod.Ldap },
        ]);
        services.AddScoped<AdministratorSeeder>();
        _services = services.BuildServiceProvider();

        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.Migrate();
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    private async Task CreateUsersAsync()
    {
        using var scope = _services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        async Task Create(string name, LoginMethod method, bool confirmed, string email)
        {
            var user = new ApplicationUser { UserName = name, Email = email, LoginMethod = method, EmailConfirmed = confirmed };
            Assert.True((await users.CreateAsync(user)).Succeeded);
        }

        // Same email on several accounts must not break seeding.
        await Create("jdoe", LoginMethod.Ldap, false, "shared@example.org");
        await Create("local@example.org", LoginMethod.Password, true, "local@example.org");
        await Create("unconfirmed@example.org", LoginMethod.Password, false, "unconfirmed@example.org");
        await Create("wrongmethod", LoginMethod.Password, true, "shared@example.org");
        await Create("other", LoginMethod.Password, true, "shared@example.org");
    }

    private async Task<bool> IsAdminAsync(string userName)
    {
        using var scope = _services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await users.IsInRoleAsync((await users.FindByNameAsync(userName))!, Roles.Administrator);
    }

    [Fact]
    public async Task Role_only_for_configured_user_name_with_matching_login_method()
    {
        await CreateUsersAsync();

        await AdministratorSeeder.RunAsync(_services);
        await AdministratorSeeder.RunAsync(_services); // idempotent

        Assert.True(await IsAdminAsync("jdoe"));
        Assert.True(await IsAdminAsync("local@example.org"));
        Assert.False(await IsAdminAsync("unconfirmed@example.org"));
        Assert.False(await IsAdminAsync("wrongmethod"));
        Assert.False(await IsAdminAsync("other"));
    }
}
