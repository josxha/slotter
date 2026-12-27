using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Bookables;
using Slotter.Data;
using Slotter.OpeningHours;

namespace Slotter.Tests.Bookables;

/// <summary>The group that test resources belong to when a test does not care about groups.</summary>
internal static class TestGroups
{
    public const string Name = "General";

    /// <summary>Id of group <see cref="Name"/> with the standard defaults and access for all; created on first use.</summary>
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

        // A group needs default opening hours: the first ones of the test, or "General hours" (always closed) if there are none.
        var schedule = await db.OpeningHoursSchedules.OrderBy(s => s.Id).FirstOrDefaultAsync()
                       ?? new OpeningHoursSchedule { Name = "General hours", NormalizedName = "GENERAL HOURS" };
        var group = new ResourceGroup
        {
            Name = Name, NormalizedName = Name.ToUpperInvariant(), DefaultSchedule = schedule, Defaults = new BookingSettings { BookableByAll = true },
        };
        db.ResourceGroups.Add(group);
        await db.SaveChangesAsync();
        return group.Id;
    }
}
