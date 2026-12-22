using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Backups;
using Slotter.DataCleanup;
using Slotter.Materials;

namespace Slotter.Tests.Materials;

/// <summary>Data cleanup and backup of the material shop.</summary>
public sealed class MaterialDataTests : MaterialTestBase
{
    private async Task<int> CleanUpAsync(DataCleanupMode mode)
    {
        var cleanup = Scope.ServiceProvider.GetRequiredService<DataCleanupService>();
        var request = new DataCleanupRequest(DataCleanupSection.MaterialSales, mode, new DateOnly(2028, 1, 1));
        var preview = await cleanup.PreviewAsync(Admin, request);
        var result = await cleanup.RunAsync(Admin, request);
        Assert.True(result.Succeeded);
        Assert.Equal(preview.Count, result.Count);
        return result.Count;
    }

    [Theory]
    [InlineData(DataCleanupMode.Anonymize)]
    [InlineData(DataCleanupMode.Delete)]
    public async Task Cleanup_affects_old_sales_and_keeps_the_stock_history(DataCleanupMode mode)
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        var sale = await SellAsync(glass, 2, Jdoe);
        Ok(await Sales.CancelAsync(P(Assistant), sale));
        await UseAsync(glass, 1, "Workshop");
        F.Time.SetLocal(new DateTime(2029, 1, 8, 9, 0, 0));
        await SellAsync(glass, 1, Jdoe);

        Assert.Equal(2, await CleanUpAsync(mode));
        Assert.Equal(0, await CleanUpAsync(mode));

        await using var db = await DbAsync();
        var sales = await db.MaterialSales.OrderBy(s => s.Id).ToListAsync();
        Assert.Equal(mode == DataCleanupMode.Delete ? 1 : 3, sales.Count);
        Assert.Equal((Jdoe.Id, Assistant.Id), (sales[^1].BuyerId, sales[^1].SoldById));
        Assert.All(sales.SkipLast(1), s => Assert.Equal((null, null, null, null), (s.BuyerId, s.SoldById, s.CancelledById, s.Purpose)));
        Assert.Equal(18m, await StockAsync(glass));
        await AssertLedgerAsync();
        var movements = await db.StockMovements.OrderBy(m => m.Id).ToListAsync();
        Assert.Equal([AdminUser.Id, null, null, null, Assistant.Id], movements.Select(m => m.ById));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Backup_restores_materials_with_sales_history_and_stocktakings(bool delete)
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        await SellAsync(glass, 2, Jdoe);
        var stocktaking = Ok(await Stocktakings.StartAsync(Admin));
        Ok(await Stocktakings.CountAsync(Admin, stocktaking, glass, 17));
        Ok(await Stocktakings.CompleteAsync(Admin, stocktaking));
        var backups = Scope.ServiceProvider.GetRequiredService<BackupService>();
        var backup = await backups.CreateAsync(Admin, [BackupSection.Materials], withoutSecrets: false);
        Assert.True(backup.Succeeded, backup.Message);
        Assert.Contains(BackupSection.Users, backup.Value!.Sections);

        if (delete)
        {
            // Data after the backup: replaced by the backup.
            await SellAsync(glass, 5, Anna);
            await MaterialAsync("New");
        }
        else
        {
            await using var gone = await DbAsync();
            await gone.StockMovements.ExecuteDeleteAsync();
            await gone.MaterialSales.ExecuteDeleteAsync();
            await gone.Stocktakings.ExecuteDeleteAsync();
            await gone.Materials.ExecuteDeleteAsync();
        }

        var strategies = Enum.GetValues<BackupSection>().ToDictionary(s => s, s => new SectionStrategy(delete, delete && s == BackupSection.Materials));
        var restored = await backups.RestoreAsync(Admin, backup.Value.FileName, new RestoreRequest([BackupSection.Materials], strategies));
        Assert.True(restored.Succeeded, restored.Message);

        Assert.Equal("Glass", Assert.Single(await Materials.GetAllAsync(Admin)).Name);
        Assert.Equal(17m, await StockAsync(glass));
        await AssertLedgerAsync();
        Assert.Equal([StockMovementKind.Stocktaking, StockMovementKind.Sale, StockMovementKind.Opening], (await Materials.GetHistoryAsync(Admin, glass))!.Select(h => h.Kind));
        var sale = Assert.Single((await Sales.GetAllAsync(Admin, null, null))!.Items);
        Assert.Equal((Jdoe.Id, 17m), (sale.Buyer!.Id, sale.Sale.Total));
        Assert.Equal(1, Assert.Single((await Stocktakings.GetAllAsync(Admin))!).Differences);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Restore_brings_a_discarded_stocktaking_back_with_its_counts_and_keeps_newer_ones(bool preferBackup)
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        var discarded = Ok(await Stocktakings.StartAsync(Admin));
        Ok(await Stocktakings.CountAsync(Admin, discarded, glass, 17));
        var backups = Scope.ServiceProvider.GetRequiredService<BackupService>();
        var backup = await backups.CreateAsync(Admin, [BackupSection.Materials], withoutSecrets: false);
        Assert.True(backup.Succeeded, backup.Message);
        Ok(await Stocktakings.DiscardAsync(Admin, discarded));
        var newer = Ok(await Stocktakings.StartAsync(Admin));
        Ok(await Stocktakings.CountAsync(Admin, newer, glass, 19));
        Ok(await Stocktakings.CompleteAsync(Admin, newer));

        var strategies = Enum.GetValues<BackupSection>().ToDictionary(s => s, s => new SectionStrategy(preferBackup && s == BackupSection.Materials, false));
        var restored = await backups.RestoreAsync(Admin, backup.Value!.FileName, new RestoreRequest([BackupSection.Materials], strategies));
        Assert.True(restored.Succeeded, restored.Message);

        Assert.Equal(17m, Assert.Single((await Stocktakings.GetAsync(Admin, discarded))!.Lines).Counted);
        Assert.Equal(19m, Assert.Single((await Stocktakings.GetAsync(Admin, newer))!.Lines).Counted);
    }

    /// <summary>Only one stocktaking can be open, so the open one of the backup takes the place of the open one in the system.</summary>
    [Theory]
    [InlineData(false, false, false, 19)]
    [InlineData(false, true, false, 17)]
    [InlineData(true, true, false, 17)]
    [InlineData(false, false, true, 19)]
    [InlineData(false, true, true, 17)]
    public async Task Restore_with_another_open_stocktaking(bool completed, bool preferBackup, bool otherInstance, decimal counted)
    {
        await InitShopAsync();
        var glass = await MaterialAsync("Glass");
        var first = Ok(await Stocktakings.StartAsync(Admin));
        Ok(await Stocktakings.CountAsync(Admin, first, glass, 17));
        var backups = Scope.ServiceProvider.GetRequiredService<BackupService>();
        var backup = await backups.CreateAsync(Admin, [BackupSection.Materials], withoutSecrets: false);
        Assert.True(backup.Succeeded, backup.Message);
        Ok(completed ? await Stocktakings.CompleteAsync(Admin, first) : await Stocktakings.DiscardAsync(Admin, first));
        var second = Ok(await Stocktakings.StartAsync(Admin));
        Ok(await Stocktakings.CountAsync(Admin, second, glass, 19));
        if (otherInstance)
        {
            await using var db = await DbAsync();
            await db.Database.ExecuteSqlAsync($"""UPDATE "InstanceSettings" SET "InstanceId" = {Guid.NewGuid()}""");
        }

        var strategies = Enum.GetValues<BackupSection>().ToDictionary(s => s, s => new SectionStrategy(preferBackup && s == BackupSection.Materials, false));
        var restored = await backups.RestoreAsync(Admin, backup.Value!.FileName, new RestoreRequest([BackupSection.Materials], strategies));
        Assert.True(restored.Succeeded, restored.Message);

        Assert.Equal(second, Assert.Single((await Stocktakings.GetAllAsync(Admin))!, s => s.CompletedAt is null).Id);
        Assert.Equal(completed ? 2 : 1, (await Stocktakings.GetAllAsync(Admin))!.Count);
        Assert.Equal(counted, Assert.Single((await Stocktakings.GetAsync(Admin, second))!.Lines).Counted);
        await AssertLedgerAsync();
    }
}
