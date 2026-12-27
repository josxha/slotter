using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Bookables;
using Slotter.Data;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Bookables;

/// <summary>Conversion of resources stored before groups held the booking defaults (resources, design "Migration").</summary>
public sealed class ResourceSettingsUpgradeTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;

    public ResourceSettingsUpgradeTests() => _scope = _f.Services.CreateScope();

    public void Dispose()
    {
        _scope.Dispose();
        _f.Dispose();
    }

    private async Task<ApplicationDbContext> DbAsync() =>
        await _scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();

    private static OpeningHoursSchedule Schedule(string name) => new() { Name = name, NormalizedName = Resource.Normalize(name) };

    /// <summary>A resource as the migration leaves it: own values, no overrides decided yet.</summary>
    private static Resource Legacy(string name, int scheduleId, int? groupId = null, decimal price = 5m, bool all = true, params string[] roles) => new()
    {
        Name = name,
        NormalizedName = Resource.Normalize(name),
        GroupId = groupId,
        Overrides = ResourceOverrides.Unmigrated,
        Own = { Price = price, BookableByAll = all },
        OwnDefaultScheduleId = scheduleId,
        OwnAccessRoles = roles.Select(r => new ResourceRole { RoleId = r }).ToList(),
    };

    private async Task<List<Resource>> ResourcesAsync()
    {
        await using var db = await DbAsync();
        return await db.Resources.AsNoTracking().OrderBy(r => r.Name).ToListAsync();
    }

    [Fact]
    public async Task Ungrouped_resources_get_a_group_whose_defaults_are_the_most_used_values()
    {
        int lab;
        int staff;
        await using (var db = await DbAsync())
        {
            var labSchedule = Schedule("Lab");
            var staffSchedule = Schedule("Staff hours");
            db.OpeningHoursSchedules.AddRange(labSchedule, staffSchedule);
            db.Roles.Add(new IdentityRole("Laser") { Id = "laser", NormalizedName = "LASER" });
            await db.SaveChangesAsync();
            (lab, staff) = (labSchedule.Id, staffSchedule.Id);
            db.Resources.AddRange(
                Legacy("Bambu X1", lab),
                Legacy("Laser cutter", staff, price: 8m, all: false, roles: "laser"),
                Legacy("Prusa MK4", lab));
            await db.SaveChangesAsync();
        }

        await using (var db = await DbAsync())
        {
            Assert.True(await ResourceSettingsUpgrade.RunAsync(db, "en"));
        }

        var resources = await ResourcesAsync();
        var group = resources[0].Group!;
        Assert.Equal("Other", group.Name);
        Assert.All(resources, r => Assert.Equal(group.Id, r.GroupId));
        Assert.Equal((5m, true, (int?)lab), (group.Defaults.Price, group.Defaults.BookableByAll, group.DefaultScheduleId));
        Assert.Equal([ResourceOverrides.None, ResourceOverrides.Price | ResourceOverrides.Access | ResourceOverrides.OpeningHours, ResourceOverrides.None],
            resources.Select(r => r.Overrides));

        // What applies is unchanged.
        var laser = resources[1];
        Assert.Equal((8m, false, staff), (laser.Price, laser.BookableByAll, laser.DefaultScheduleId));
        Assert.Equal(["laser"], laser.AccessRoleIds);
        Assert.Equal((5m, lab), (resources[0].Price, resources[0].DefaultScheduleId));
        Assert.Null(resources[0].OwnDefaultScheduleId);

        await using (var db = await DbAsync())
        {
            Assert.False(await ResourceSettingsUpgrade.RunAsync(db, "en"));
        }
    }

    [Fact]
    public async Task Existing_group_keeps_its_defaults_and_a_group_without_resources_gets_the_first_schedule()
    {
        int lab;
        int printing;
        await using (var db = await DbAsync())
        {
            var zeta = Schedule("Zeta");
            var labSchedule = Schedule("Lab");
            db.OpeningHoursSchedules.AddRange(zeta, labSchedule);
            var other = new ResourceGroup { Name = "Other", NormalizedName = "OTHER", Defaults = { Price = 2m }, DefaultSchedule = zeta };
            var empty = new ResourceGroup { Name = "Empty", NormalizedName = "EMPTY" };
            db.ResourceGroups.AddRange(other, empty);
            await db.SaveChangesAsync();
            (lab, printing) = (labSchedule.Id, other.Id);
            db.Resources.AddRange(Legacy("Printer", zeta.Id, other.Id, price: 2m), Legacy("Sewing machine", lab));
            await db.SaveChangesAsync();
        }

        await using (var db = await DbAsync())
        {
            Assert.True(await ResourceSettingsUpgrade.RunAsync(db, "en"));
        }

        await using (var db = await DbAsync())
        {
            var groups = await db.ResourceGroups.AsNoTracking().OrderBy(g => g.Name).ToListAsync();
            Assert.Equal(["Empty", "Other", "Other (2)"], groups.Select(g => g.Name));
            Assert.Equal(lab, groups[0].DefaultScheduleId);
            Assert.Equal(2m, groups[1].Defaults.Price);
        }

        var resources = await ResourcesAsync();
        Assert.Equal((printing, ResourceOverrides.None), (resources[0].GroupId, resources[0].Overrides));
        Assert.Equal(("Other (2)", ResourceOverrides.None), (resources[1].Group!.Name, resources[1].Overrides));
    }

    [Fact]
    public async Task Group_without_resources_and_schedules_gets_a_new_schedule()
    {
        await using (var db = await DbAsync())
        {
            db.ResourceGroups.Add(new ResourceGroup { Name = "Empty", NormalizedName = "EMPTY" });
            await db.SaveChangesAsync();
        }

        await using (var db = await DbAsync())
        {
            Assert.True(await ResourceSettingsUpgrade.RunAsync(db, "en"));
        }

        await using (var db = await DbAsync())
        {
            var group = await db.ResourceGroups.AsNoTracking().Include(g => g.DefaultSchedule).SingleAsync();
            Assert.Equal(ResourceSettingsUpgrade.DefaultScheduleName("en"), group.DefaultSchedule!.Name);
        }
    }

    [Fact]
    public void Created_names_are_in_the_content_language()
    {
        Assert.Equal(("Sonstige", "Standard"), (ResourceSettingsUpgrade.OtherGroupName("de"), ResourceSettingsUpgrade.DefaultScheduleName("de")));
        Assert.Equal(("Other", "Default"), (ResourceSettingsUpgrade.OtherGroupName("en"), ResourceSettingsUpgrade.DefaultScheduleName("en")));
    }
}
