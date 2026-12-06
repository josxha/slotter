using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.OpeningHours;

namespace Slotter.Tests.Data;

/// <summary>The advisory write lock of <see cref="WriteLock"/> against a real PostgreSQL database.</summary>
public sealed class WriteLockTests : IDisposable
{
    private static readonly TimeSpan Blocked = TimeSpan.FromMilliseconds(500);

    private readonly TestDatabase _database = TestDatabase.Create();
    private readonly ServiceProvider _services;

    public WriteLockTests()
    {
        _services = TestDatabase.Services(_database.ConnectionString);
    }

    public void Dispose()
    {
        _services.Dispose();
        _database.Dispose();
    }

    private ApplicationDbContext NewContext() => _services.CreateScope().ServiceProvider.GetRequiredService<ApplicationDbContext>();

    [Fact]
    public async Task Single_command_SaveChanges_waits_for_a_transaction_holding_the_lock()
    {
        await using var holder = NewContext();
        await using var transaction = await holder.Database.BeginTransactionAsync();

        await using var writer = NewContext();
        writer.OpeningHoursSchedules.Add(new OpeningHoursSchedule { Name = "Default", NormalizedName = "DEFAULT" });
        var save = writer.SaveChangesAsync();

        await Task.Delay(Blocked);
        Assert.False(save.IsCompleted);
        await transaction.CommitAsync();
        Assert.Equal(1, await save);
    }

    [Fact]
    public async Task Lock_timeout_applies_only_to_taking_the_lock()
    {
        await using var db = NewContext();
        await using var transaction = await db.Database.BeginTransactionAsync();

        var timeout = await db.Database.SqlQueryRaw<string>("SHOW lock_timeout").ToListAsync();

        Assert.Equal("0", Assert.Single(timeout));
    }

    [Fact]
    public async Task Migrating_does_not_wait_for_the_write_lock()
    {
        using var empty = TestDatabase.CreateEmpty();
        await using var services = TestDatabase.Services(empty.ConnectionString);
        await using var holder = services.CreateScope().ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await holder.Database.BeginTransactionAsync();

        await services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1));

        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task Concurrent_migrations_both_succeed()
    {
        using var empty = TestDatabase.CreateEmpty();
        await using var services = TestDatabase.Services(empty.ConnectionString);

        await Task.WhenAll(services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1)), services.MigrateDatabaseAsync(TimeSpan.FromMinutes(1)));

        await using var scope = services.CreateAsyncScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.GetPendingMigrationsAsync());
    }
}
