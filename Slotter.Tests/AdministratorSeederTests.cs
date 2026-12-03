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
        services.Configure<AuthorizationSettings>(s => s.AdministratorEmails = ["admin@example.org", "missing@example.org"]);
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

    private async Task<ApplicationUser> CreateUserAsync(UserManager<ApplicationUser> users, string email)
    {
        var user = new ApplicationUser { UserName = email, Email = email };
        Assert.True((await users.CreateAsync(user)).Succeeded);
        return user;
    }

    [Fact]
    public async Task Configured_email_gets_role_and_others_do_not()
    {
        using (var scope = _services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await CreateUserAsync(users, "admin@example.org");
            await CreateUserAsync(users, "user@example.org");
        }

        await AdministratorSeeder.RunAsync(_services);
        await AdministratorSeeder.RunAsync(_services); // idempotent

        using (var scope = _services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True(await users.IsInRoleAsync((await users.FindByEmailAsync("admin@example.org"))!, Roles.Administrator));
            Assert.False(await users.IsInRoleAsync((await users.FindByEmailAsync("user@example.org"))!, Roles.Administrator));
        }
    }
}
