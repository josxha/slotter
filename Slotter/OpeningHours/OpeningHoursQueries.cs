using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Data;

namespace Slotter.OpeningHours;

/// <summary>Read access to schedules and effective opening hours. No permission needed (FR-016); usable by other features.</summary>
public sealed class OpeningHoursQueries(IDbContextFactory<ApplicationDbContext> dbFactory, IOptions<OpeningHoursOptions> options)
{
    /// <summary>All schedules, sorted by name.</summary>
    public async Task<List<Schedule>> ListAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var list = await Full(db).ToListAsync();
        return list.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>The schedule with periods and overrides, or null.</summary>
    public async Task<Schedule?> GetAsync(int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await Full(db).SingleOrDefaultAsync(s => s.Id == id);
    }

    /// <summary>The schedule and the effective hours of the seven days starting on <paramref name="monday"/>, or null.</summary>
    public async Task<(Schedule Schedule, IReadOnlyList<DayHours> Days)?> GetWeekAsync(int id, DateOnly monday)
    {
        var chain = await LoadChainAsync(id);
        if (!chain.TryGetValue(id, out var schedule))
        {
            return null;
        }

        return (schedule, new OpeningHoursCalculator(chain).GetRange(id, monday, 7));
    }

    /// <summary>Whether the schedule is open at <paramref name="instant"/> in the configured time zone (FR-014, FR-021).</summary>
    public async Task<bool> IsOpenAsync(int id, DateTimeOffset instant)
    {
        var chain = await LoadChainAsync(id);
        return new OpeningHoursCalculator(chain).IsOpen(id, instant, options.Value.TimeZoneInfo);
    }

    /// <summary>The schedule and all its ancestors, with periods and overrides.</summary>
    public async Task<Dictionary<int, Schedule>> LoadChainAsync(int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var chain = new Dictionary<int, Schedule>();
        int? next = id;
        while (next is { } current && !chain.ContainsKey(current))
        {
            var schedule = await Full(db).SingleOrDefaultAsync(s => s.Id == current);
            if (schedule is null)
            {
                break;
            }

            chain[current] = schedule;
            next = schedule.ParentId;
        }

        return chain;
    }

    internal static IQueryable<Schedule> Full(ApplicationDbContext db) =>
        db.Schedules.AsNoTracking().Include(s => s.SeasonalPeriods).Include(s => s.Overrides).AsSplitQuery();
}
