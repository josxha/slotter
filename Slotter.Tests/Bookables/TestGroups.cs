using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Bookables;
using Slotter.Data;

namespace Slotter.Tests.Bookables;

/// <summary>The group that test resources belong to when a test does not care about groups.</summary>
internal static class TestGroups
{
    public const string Name = "General";

    /// <summary>Id of group <see cref="Name"/> with the standard defaults; created on first use.</summary>
    public static async Task<int> IdAsync(IServiceProvider services)
    {
        await using var db = await services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await IdAsync(db);
    }

    public static async Task<int> IdAsync(ApplicationDbContext db)
    {
        var existing = await db.ResourceGroups.IgnoreAutoIncludes().Where(g => g.Name == Name).Select(g => (int?)g.Id).FirstOrDefaultAsync();
        if (existing is { } id)
        {
            return id;
        }

        var group = new ResourceGroup { Name = Name, NormalizedName = Name.ToUpperInvariant() };
        db.ResourceGroups.Add(group);
        await db.SaveChangesAsync();
        return group.Id;
    }
}
