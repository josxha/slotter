using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Roles;

namespace Slotter.Tests;

/// <summary>SQLite in-memory database with migrations, authorization and role services.</summary>
public abstract class RoleTestBase : IDisposable
{
    protected const string Admin = "admin";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    protected readonly ServiceProvider Services;

    protected RoleTestBase(bool withAdmin = true)
    {
        connection.Open();
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddDbContextFactory<ApplicationDbContext>(o => o.UseSqlite(connection));
        collection.AddAuthorizationCore();
        collection.AddAppAuthorization();
        collection.AddScoped<RoleService>();
        collection.AddScoped<AdministratorBootstrap>();
        Services = collection.BuildServiceProvider();

        using var db = CreateDb();
        db.Database.Migrate();
        if (withAdmin)
        {
            TestUsers.AddUser(db, Admin, "Ada", "Admin", roleIds: ApplicationRole.AdministratorId);
        }
    }

    protected ApplicationDbContext CreateDb() =>
        Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext();

    protected RoleService Roles => Services.GetRequiredService<RoleService>();

    protected static ClaimsPrincipal As(string? userId) => TestUsers.Principal(userId);

    protected void AddUser(string id, string? first = null, string? last = null, string? email = null, params string[] roles)
    {
        using var db = CreateDb();
        TestUsers.AddUser(db, id, first, last, email, roles);
    }

    protected async Task<bool> HasAsync(string userId, string permission) =>
        (await Services.GetRequiredService<IAuthorizationService>().AuthorizeAsync(As(userId), permission)).Succeeded;

    protected async Task<string> CreateRoleAsync(string name, params string[] permissions)
    {
        var result = await Roles.SaveAsync(As(Admin), new RoleInput { Name = name, Permissions = [.. permissions] });
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Key)));
        return result.Id!;
    }

    protected async Task<RoleSummary> GetRoleAsync(string id) => (await Roles.ListAsync(As(Admin))).Single(r => r.Id == id);

    public void Dispose()
    {
        Services.Dispose();
        connection.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>Migrated SQLite file database with role services; one connection per operation.</summary>
internal sealed class FileDatabase : IDisposable
{
    private readonly string file = Path.Combine(Path.GetTempPath(), $"slotter-test-{Guid.NewGuid():N}.db");
    public readonly ServiceProvider Services;

    public FileDatabase()
    {
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddDbContextFactory<ApplicationDbContext>(o => o.UseSqlite($"DataSource={file};Pooling=False;Default Timeout=30"));
        collection.AddAuthorizationCore();
        collection.AddAppAuthorization();
        collection.AddScoped<RoleService>();
        Services = collection.BuildServiceProvider();
        using var db = Factory.CreateDbContext();
        db.Database.Migrate();
    }

    public IDbContextFactory<ApplicationDbContext> Factory => Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();

    public void Dispose()
    {
        Services.Dispose();
        File.Delete(file);
    }
}
