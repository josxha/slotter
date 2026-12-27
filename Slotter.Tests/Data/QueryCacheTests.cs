using System.Globalization;
using System.Security.Claims;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Bookables;
using Slotter.Data;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;
using Slotter.Tests.Bookables;

namespace Slotter.Tests.Data;

public sealed class QueryCacheTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;
    private ApplicationUser _admin = null!;
    private int _lab;

    public QueryCacheTests() => _scope = _f.Services.CreateScope();

    public void Dispose()
    {
        _scope.Dispose();
        _f.Dispose();
    }

    private ClaimsPrincipal Admin => AccessControlFixture.Principal(_admin);

    private T Get<T>() where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    private async Task InitAsync()
    {
        _admin = await _f.CreateUserAsync("admin");
        _lab = (await Get<OpeningHoursService>().SaveAsync(Admin, new OpeningHoursSchedule { Name = "Lab" })).Id!.Value;
    }

    private async Task<int> CreateResourceAsync(string name, params int[] optionIds)
    {
        var r = ResourceRulesTests.Valid(name, await TestGroups.IdAsync(_scope.ServiceProvider));
        r.DefaultScheduleId = _lab;
        r.Options.AddRange(optionIds.Select(id => new ResourceOptionAssignment { OptionId = id }));
        var result = await Get<ResourceService>().SaveAsync(Admin, r);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    private int Hits(string table) => _f.Cache.Events.Count(e =>
        e.EventId == CacheableLogEventId.CacheHit && e.CommandText?.Contains($"\"{table}\"", StringComparison.Ordinal) == true);

    [Fact]
    public void Cache_takes_no_lock()
    {
        // Decision 059: disposing the keyed lock pool can throw while a query releases a lock.
        Assert.Equal(EFLockMode.None, Get<IOptions<EFCoreSecondLevelCacheSettings>>().Value.CacheLockOptions.Mode);
    }

    [Fact]
    public void Cached_types_reference_only_cached_types()
    {
        // Closed under foreign keys: no cached table can reference an account or a user-owned row, whatever the column is called.
        using var scope = _f.Services.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Model;
        var cached = model.GetEntityTypes().Where(e => QueryCache.CachedTypes.Contains(e.ClrType)).ToHashSet();
        Assert.All(QueryCache.CachedTypes, t => Assert.Contains(cached, e => e.ClrType == t));
        foreach (var type in cached)
        {
            foreach (var fk in type.GetForeignKeys())
            {
                Assert.True(cached.Contains(fk.PrincipalEntityType), $"{type.DisplayName()} references {fk.PrincipalEntityType.DisplayName()}");
            }

            Assert.DoesNotContain(type.ClrType.GetProperties(), p => p.PropertyType == typeof(ApplicationUser));
        }
    }

    [Fact]
    public async Task Catalog_queries_are_served_from_the_cache()
    {
        await InitAsync();
        await CreateResourceAsync("Laser");
        var resources = Get<ResourceService>();
        await resources.GetAllAsync();
        var before = Hits("Resources");
        var list = await resources.GetAllAsync();
        Assert.Equal("Laser", Assert.Single(list).Name);
        Assert.True(Hits("Resources") > before);
    }

    [Fact]
    public async Task Queries_with_user_data_are_never_cached()
    {
        await InitAsync();
        var factory = Get<IDbContextFactory<ApplicationDbContext>>();
        for (var i = 0; i < 2; i++)
        {
            await using var db = await factory.CreateDbContextAsync();
            await db.Users.AsNoTracking().ToListAsync();
            await db.Bookings.AsNoTracking().Where(b => db.Resources.Any(r => r.Id == b.ResourceId)).ToListAsync();
            await db.Resources.AsNoTracking().Where(r => r.OwnAccessRoles.Any(role => db.UserRoles.Any(ur => ur.RoleId == role.RoleId && ur.UserId == _admin.Id)))
                .ToListAsync();
        }

        // AccessControlFixture.Dispose also fails the test if any query outside the catalog was cached.
        Assert.DoesNotContain(_f.Cache.Stored, sql => new[] { "\"AspNetUsers\"", "\"Bookings\"", "\"AspNetUserRoles\"" }.Any(t => sql.Contains(t, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Change_is_visible_at_once()
    {
        await InitAsync();
        var id = await CreateResourceAsync("Laser");
        var resources = Get<ResourceService>();
        await resources.GetAllAsync();
        await resources.GetAllAsync();
        var resource = (await resources.GetAsync(id))!;
        resource.Name = "Laser cutter";
        Assert.True((await resources.SaveAsync(Admin, resource)).Succeeded);
        Assert.Equal("Laser cutter", Assert.Single(await resources.GetAllAsync()).Name);
    }

    [Fact]
    public async Task Rows_deleted_by_cascade_are_not_served_from_the_cache()
    {
        await InitAsync();
        var options = Get<ResourceOptionService>();
        var material = (await options.SaveAsync(Admin, new ResourceOption { Name = "Material", Values = [new ResourceOptionValue { Name = "PLA" }] })).Id!.Value;
        var printer = await CreateResourceAsync("Printer", material);
        Assert.Equal(1, Assert.Single(await options.GetAllAsync()).ResourceCount);
        Assert.Equal(1, Assert.Single(await options.GetAllAsync()).ResourceCount);

        Assert.True((await Get<ResourceService>().DeleteAsync(Admin, printer)).Succeeded);

        Assert.Equal(0, Assert.Single(await options.GetAllAsync()).ResourceCount);
    }

    [Fact]
    public async Task Bulk_delete_clears_the_cache()
    {
        await InitAsync();
        await CreateResourceAsync("Laser");
        var resources = Get<ResourceService>();
        await resources.GetAllAsync();
        await resources.GetAllAsync();
        await using (var db = await Get<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            await db.Resources.ExecuteDeleteAsync();
        }

        Assert.Empty(await resources.GetAllAsync());
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(1440, true)]
    [InlineData(0, false)]
    [InlineData(-5, false)]
    public async Task Expiration_is_validated_at_startup(int minutes, bool valid)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["QueryCache:ExpirationMinutes"] = minutes.ToString(CultureInfo.InvariantCulture) })
            .Build();
        await using var provider = new ServiceCollection().AddQueryCache(configuration).BuildServiceProvider();
        var validate = () => provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync();
        if (valid)
        {
            await validate();
        }
        else
        {
            Assert.Contains("QueryCache:ExpirationMinutes", (await Assert.ThrowsAsync<OptionsValidationException>(validate)).Message);
        }
    }
}
