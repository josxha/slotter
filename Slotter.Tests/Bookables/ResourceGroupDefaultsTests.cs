using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.OpeningHours;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Bookables;

/// <summary>Booking settings held by the group and overridden by resources (resource-groups, resources).</summary>
public sealed class ResourceGroupDefaultsTests : BookingTestBase
{
    private ResourceGroupService Groups => Scope.ServiceProvider.GetRequiredService<ResourceGroupService>();

    private async Task<int> GroupAsync(Action<ResourceGroup> configure)
    {
        var group = new ResourceGroup { Name = "Lasers", DefaultScheduleId = Lab, Defaults = { BookableByAll = true } };
        configure(group);
        var result = await Groups.SaveAsync(Admin, group);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    private async Task<ResourceResult> ChangeGroupAsync(int id, Action<ResourceGroup> change)
    {
        var group = (await Groups.GetAsync(id))!;
        change(group);
        return await Groups.SaveAsync(Admin, group);
    }

    private async Task<int> InheritingAsync(string name, int groupId, Action<Resource>? configure = null)
    {
        var resource = new Resource { Name = name, GroupId = groupId };
        configure?.Invoke(resource);
        var result = await Resources.SaveAsync(Admin, resource);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Resource_takes_every_setting_from_its_group_until_it_overrides_it()
    {
        await InitAsync();
        var group = await GroupAsync(g => (g.Defaults.Price, g.Defaults.SlotMinutes) = (4m, 60));
        var cutter = await InheritingAsync("Laser cutter", group);
        var engraver = await InheritingAsync("Engraver", group, r => r.Price = 9m);

        Assert.True((await ChangeGroupAsync(group, g => g.Defaults.Price = 6m)).Succeeded);

        var inheriting = (await Resources.GetAsync(cutter))!;
        Assert.Equal((6m, 60, Lab, ResourceOverrides.None), (inheriting.Price, inheriting.SlotMinutes, inheriting.DefaultScheduleId, inheriting.Overrides));
        var overriding = (await Resources.GetAsync(engraver))!;
        Assert.Equal((9m, 60, ResourceOverrides.Price), (overriding.Price, overriding.SlotMinutes, overriding.Overrides));
    }

    [Fact]
    public async Task Booking_horizon_of_the_group_applies_until_a_resource_overrides_it_with_no_limit()
    {
        await InitAsync();
        var group = await GroupAsync(g => g.Defaults.BookingHorizonMinutes = 10080);
        var cutter = await InheritingAsync("Laser cutter", group);
        var engraver = await InheritingAsync("Engraver", group, r => r.BookingHorizonMinutes = null);

        Assert.Equal((10080, ResourceOverrides.None), ((await Resources.GetAsync(cutter))!.BookingHorizonMinutes, (await Resources.GetAsync(cutter))!.Overrides));
        var overriding = (await Resources.GetAsync(engraver))!;
        Assert.Equal(((int?)null, ResourceOverrides.BookingHorizon), (overriding.BookingHorizonMinutes, overriding.Overrides));
        Assert.Null((await Groups.GetAsync(await GroupAsync(g => g.Name = "Printers")))!.Defaults.BookingHorizonMinutes);
    }

    [Fact]
    public async Task Cancellation_deadline_of_the_group_applies_to_an_inheriting_resource()
    {
        await InitAsync();
        var group = await GroupAsync(g => g.Defaults.CancellationDeadlineMinutes = 2880);
        var cutter = await InheritingAsync("Laser cutter", group);
        var wednesday = Monday.AddDays(2);
        var id = await BookAsync(Jdoe, At(wednesday, "13:00"), At(wednesday, "14:00"), cutter);
        F.Time.SetLocal(At(Monday, "14:00"));

        var late = await Bookings.CancelAsync(P(Jdoe), id);

        Assert.Equal([new BookingProblem(BookingProblemCode.CancellationDeadlinePassed, From: At(Monday, "13:00"))], late.Problems);
    }

    [Fact]
    public async Task Option_values_are_checked_against_the_slot_length_of_the_group()
    {
        await InitAsync();
        var options = Scope.ServiceProvider.GetRequiredService<ResourceOptionService>();
        var bookingType = await CreateOptionAsync("Booking type", new ResourceOptionValue { Name = "Lending", SlotMinutes = 120 });
        var group = await GroupAsync(g => g.Defaults.SlotMinutes = 60);
        await InheritingAsync("Sewing machine", group, r => r.Options.Add(new ResourceOptionAssignment { OptionId = bookingType.Id }));

        bookingType.Values[0].SlotMinutes = 90;
        var result = await options.SaveAsync(Admin, bookingType);

        Assert.Equal((ResourceIssueCodes.OptionSlotNotMultiple, "Sewing machine"), (result.Errors.Single().Code, result.Errors.Single().Args[0]));
    }

    [Fact]
    public async Task Turning_an_override_off_drops_the_own_value()
    {
        await InitAsync();
        var group = await GroupAsync(g => g.Defaults.Price = 5m);
        var cutter = await InheritingAsync("Laser cutter", group, r => r.Price = 6m);
        var resource = (await Resources.GetAsync(cutter))!;

        resource.Overrides &= ~ResourceOverrides.Price;
        Assert.True((await Resources.SaveAsync(Admin, resource)).Succeeded);

        var saved = (await Resources.GetAsync(cutter))!;
        Assert.Equal((5m, ResourceOverrides.None, 0m), (saved.Price, saved.Overrides, saved.Own.Price));
    }

    [Fact]
    public void Setting_from_a_group_that_is_not_loaded_throws()
    {
        var resource = new Resource { Name = "Laser cutter", GroupId = 3 };

        Assert.Throws<InvalidOperationException>(() => resource.SlotMinutes);
        Assert.Equal(30, new Resource { Name = "New", Own = { SlotMinutes = 30 } }.SlotMinutes);
        Assert.Equal(45, new Resource { GroupId = 3, Overrides = ResourceOverrides.Unmigrated, Own = { SlotMinutes = 45 } }.SlotMinutes);
    }

    [Fact]
    public async Task Group_access_roles_decide_who_may_book_an_inheriting_resource()
    {
        await InitAsync();
        var group = await GroupAsync(g =>
        {
            g.Defaults.BookableByAll = false;
            g.AccessRoles = [new ResourceGroupRole { RoleId = StaffRole }];
        });
        var cutter = await InheritingAsync("Laser cutter", group);

        Assert.False((await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), cutter))).Succeeded);
        Assert.True((await Bookings.CreateAsync(P(Assistant), Request(Assistant, At(Monday, "13:00"), At(Monday, "14:00"), cutter))).Succeeded);
    }

    [Fact]
    public async Task Group_needs_a_default_schedule_and_roles_when_not_bookable_by_all()
    {
        await InitAsync();
        var result = await Groups.SaveAsync(Admin, new ResourceGroup { Name = "Lasers", Defaults = { BookableByAll = false } });

        Assert.Equal([ResourceIssueCodes.AccessRoleRequired, ResourceIssueCodes.ScheduleRequired], result.Errors.Select(e => e.Code).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Group_change_that_makes_a_resource_invalid_is_refused_and_names_it()
    {
        await InitAsync();
        var group = await GroupAsync(g => g.Defaults.SlotMinutes = 15);
        await InheritingAsync("Laser cutter", group, r => r.MinDurationMinutes = 45);

        var result = await ChangeGroupAsync(group, g => g.Defaults.SlotMinutes = 30);

        var issue = Assert.Single(result.Errors);
        Assert.Equal((ResourceIssueCodes.GroupBreaksResources, "Laser cutter"), (issue.Code, issue.Args.Single()));
    }

    [Fact]
    public async Task Resource_without_group_or_unknown_group_is_refused()
    {
        await InitAsync();

        Assert.Contains(ResourceIssueCodes.GroupRequired, (await Resources.SaveAsync(Admin, new Resource { Name = "Laser cutter" })).Errors.Select(e => e.Code));
        Assert.Contains(ResourceIssueCodes.UnknownGroup,
            (await Resources.SaveAsync(Admin, new Resource { Name = "Laser cutter", GroupId = 999 })).Errors.Select(e => e.Code));
    }

    [Fact]
    public async Task Schedule_and_role_used_by_a_group_cannot_be_deleted()
    {
        await InitAsync();
        var staffHours = (await Scope.ServiceProvider.GetRequiredService<OpeningHoursService>()
            .SaveAsync(Admin, new OpeningHoursSchedule { Name = "Staff hours" })).Id!.Value;
        await GroupAsync(g => g.RoleSchedules = [new ResourceGroupRoleSchedule { RoleId = StaffRole, ScheduleId = staffHours }]);

        Assert.False((await Scope.ServiceProvider.GetRequiredService<OpeningHoursService>().DeleteAsync(Admin, staffHours)).Succeeded);
        Assert.False((await F.Roles(Scope).DeleteAsync(Admin, StaffRole)).Succeeded);
    }
}
