using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;
using static Slotter.Tests.OpeningHours.ScheduleBuilder;

namespace Slotter.Tests.Bookables;

public sealed class ResourceServiceTests : IDisposable
{
    // 2027-01-04 is a Monday.
    private static readonly DateTime Monday = new(2027, 1, 4);

    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;
    private readonly ResourceService _service;
    private readonly RoleService _roles;
    private readonly OpeningHoursService _openingHours;
    private ApplicationUser _admin = null!;
    private int _lab;

    public ResourceServiceTests()
    {
        _scope = _f.Services.CreateScope();
        _service = _scope.ServiceProvider.GetRequiredService<ResourceService>();
        _roles = _f.Roles(_scope);
        _openingHours = _scope.ServiceProvider.GetRequiredService<OpeningHoursService>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _f.Dispose();
    }

    private ClaimsPrincipal Admin => AccessControlFixture.Principal(_admin);

    private async Task InitAsync()
    {
        _admin = await _f.CreateUserAsync("admin");
        _lab = await CreateScheduleAsync("Lab");
    }

    private async Task<int> CreateScheduleAsync(string name)
    {
        var schedule = new OpeningHoursSchedule { Name = name }.OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "12:00", "18:00");
        var result = await _openingHours.SaveAsync(Admin, schedule);
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    private async Task<string> CreateRoleAsync(string name, params string[] permissions)
    {
        var result = await _roles.SaveAsync(Admin, null, name, permissions);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors));
        return result.Id!;
    }

    private Resource New(string name, params string[] accessRoles)
    {
        var r = ResourceRulesTests.Valid(name);
        r.DefaultScheduleId = _lab;
        r.BookableByAll = accessRoles.Length == 0;
        r.Roles.AddRange(accessRoles.Select(id => new ResourceRole { RoleId = id, Kind = ResourceRoleKind.Access }));
        return r;
    }

    private async Task<int> SaveAsync(Resource r)
    {
        var result = await _service.SaveAsync(Admin, r);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Create_edit_and_list()
    {
        await InitAsync();
        var laser = await CreateRoleAsync("Laser");
        var staff = await CreateRoleAsync("Staff");
        var staffHours = await CreateScheduleAsync("Staff hours");
        var r = New("Laser cutter", laser);
        r.Materials.Add(new ResourceMaterial { Name = "Acrylic", PricePerHour = 2m });
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = staff, ScheduleId = staffHours });
        var id = await SaveAsync(r);
        var printer = New("3D printer");
        printer.PricePerHour = 1m;
        printer.Instances = 4;
        await SaveAsync(printer);

        var loaded = (await _service.GetAsync(id))!;
        var materialId = loaded.Materials.Single().Id;
        loaded.PricePerHour = 6m;
        loaded.Materials.Single().Name = "Acrylic 3 mm";
        loaded.Materials.Add(new ResourceMaterial { Name = "Wood", PricePerHour = 1m, PriceMode = MaterialPriceMode.Replaces });
        loaded.Roles.Add(new ResourceRole { RoleId = staff, Kind = ResourceRoleKind.SelfBooking });
        loaded.SelfBookingEveryone = false;
        await SaveAsync(loaded);

        var reloaded = (await _service.GetAsync(id))!;
        Assert.Equal(6m, reloaded.PricePerHour);
        Assert.Equal(["Acrylic 3 mm", "Wood"], reloaded.Materials.Select(m => m.Name));
        Assert.Equal(materialId, reloaded.Materials[0].Id);
        Assert.Equal([staff], reloaded.RoleIds(ResourceRoleKind.SelfBooking));
        Assert.Equal(staffHours, reloaded.RoleSchedules.Single().ScheduleId);

        var list = await _service.GetAllAsync();
        Assert.Equal(["3D printer", "Laser cutter"], list.Select(x => x.Name));
        Assert.True(list[0].BookableByAll);
        Assert.Equal(["Laser"], list[1].AccessRoles);
        Assert.Equal("Lab", list[1].DefaultSchedule);

        var events = (await _f.EventsAsync()).Where(e => e.Category == EventCategory.Resources).Select(e => e.Type).ToList();
        Assert.Equal([EventTypes.Resources.Created, EventTypes.Resources.Created, EventTypes.Resources.Changed], events);
    }

    [Fact]
    public async Task Duplicate_name_is_rejected()
    {
        await InitAsync();
        await SaveAsync(New("Laser cutter"));
        var result = await _service.SaveAsync(Admin, New(" laser CUTTER "));
        Assert.Equal((ResourceIssueCodes.NameDuplicate, ResourceFields.Name), (result.Errors.Single().Code, result.Errors.Single().Field));
    }

    [Fact]
    public async Task Unknown_role_or_schedule_is_rejected()
    {
        await InitAsync();
        Assert.Equal(ResourceIssueCodes.UnknownRole, (await _service.SaveAsync(Admin, New("A", "missing"))).Errors.Single().Code);
        var r = New("B");
        r.DefaultScheduleId = 999;
        Assert.Equal(ResourceIssueCodes.UnknownSchedule, (await _service.SaveAsync(Admin, r)).Errors.Single().Code);
    }

    [Fact]
    public async Task Delete_removes_resource_and_records_event()
    {
        await InitAsync();
        var laser = await CreateRoleAsync("Laser");
        var r = New("Laser cutter", laser);
        r.Materials.Add(new ResourceMaterial { Name = "Acrylic" });
        var id = await SaveAsync(r);

        Assert.True((await _service.DeleteAsync(Admin, id)).Succeeded);
        Assert.Null(await _service.GetAsync(id));
        Assert.Equal(ResourceIssueCodes.ResourceNotFound, (await _service.DeleteAsync(Admin, id)).Errors.Single().Code);
        Assert.Contains(await _f.EventsAsync(), e => e.Type == EventTypes.Resources.Deleted && e.SubjectName == "Laser cutter");

        // Role is free again.
        Assert.True((await _roles.DeleteAsync(Admin, laser)).Succeeded);
    }

    [Fact]
    public async Task Check_booking_for_role_holder_non_holder_and_others()
    {
        await InitAsync();
        var laser = await CreateRoleAsync("Laser");
        var desk = await CreateRoleAsync("Desk", Permissions.BookForOthers);
        var r = New("Laser cutter", laser);
        r.SelfBookingEveryone = true;
        var id = await SaveAsync(r);
        var anna = await _f.CreateUserAsync("anna");
        var ben = await _f.CreateUserAsync("ben");
        var carl = await _f.CreateUserAsync("carl");
        Assert.True((await _roles.AddMemberAsync(Admin, laser, anna.Id)).Succeeded);
        Assert.True((await _roles.AddMemberAsync(Admin, desk, carl.Id)).Succeeded);
        var start = Monday.AddHours(13);

        Assert.Empty((await _service.CheckBookingAsync(anna.Id, anna.Id, id, start, start.AddHours(1), null))!);
        Assert.Equal([BookingViolation.NoAccess], await _service.CheckBookingAsync(ben.Id, ben.Id, id, start, start.AddHours(1), null));
        Assert.Empty((await _service.CheckBookingAsync(carl.Id, anna.Id, id, start, start.AddHours(1), null))!);
        Assert.Contains(BookingViolation.NotAllowedForOthers, (await _service.CheckBookingAsync(anna.Id, carl.Id, id, start, start.AddHours(1), null))!);
        Assert.Equal([BookingViolation.NoAccess], await _service.CheckBookingAsync(_admin.Id, ben.Id, id, start, start.AddHours(1), null));
        Assert.Null(await _service.CheckBookingAsync(anna.Id, anna.Id, 999, start, start.AddHours(1), null));

        // Role change applies immediately.
        Assert.True((await _roles.AddMemberAsync(Admin, laser, ben.Id)).Succeeded);
        Assert.Empty((await _service.CheckBookingAsync(ben.Id, ben.Id, id, start, start.AddHours(1), null))!);
    }

    [Fact]
    public async Task Check_booking_uses_role_schedule_with_parent_chain()
    {
        await InitAsync();
        var staff = await CreateRoleAsync("Staff");
        var building = await CreateScheduleAsync("Building");
        var early = new OpeningHoursSchedule { Name = "Early", ParentScheduleId = building }.Open(DayOfWeek.Monday, "12:00", "13:00");
        var earlyId = (await _openingHours.SaveAsync(Admin, early)).Id!.Value;
        var r = New("Printer");
        r.SelfBookingEveryone = true;
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = staff, ScheduleId = earlyId });
        var id = await SaveAsync(r);
        var sam = await _f.CreateUserAsync("sam");
        Assert.True((await _roles.AddMemberAsync(Admin, staff, sam.Id)).Succeeded);

        Assert.Empty((await _service.CheckBookingAsync(sam.Id, sam.Id, id, Monday.AddHours(12), Monday.AddHours(13), null))!);
        Assert.Equal([BookingViolation.OutsideOpeningHours],
            await _service.CheckBookingAsync(sam.Id, sam.Id, id, Monday.AddHours(10), Monday.AddHours(11), null));
    }

    [Fact]
    public async Task Schedule_used_by_resource_cannot_be_deleted()
    {
        await InitAsync();
        var staff = await CreateRoleAsync("Staff");
        var staffHours = await CreateScheduleAsync("Staff hours");
        var r = New("Printer");
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = staff, ScheduleId = staffHours });
        await SaveAsync(r);
        await SaveAsync(New("Laser cutter"));

        var labResult = await _openingHours.DeleteAsync(Admin, _lab);
        var issue = labResult.Errors.Single();
        Assert.Equal(DeleteIssueCodes.ScheduleUsedByResource, issue.Code);
        Assert.Equal("Laser cutter, Printer", issue.Args[1]);
        Assert.Equal(DeleteIssueCodes.ScheduleUsedByResource, (await _openingHours.DeleteAsync(Admin, staffHours)).Errors.Single().Code);
    }

    [Fact]
    public async Task Role_used_by_resource_cannot_be_deleted()
    {
        await InitAsync();
        var laser = await CreateRoleAsync("Laser");
        var staff = await CreateRoleAsync("Staff");
        var self = await CreateRoleAsync("Self");
        var unused = await CreateRoleAsync("Unused");
        var r = New("Laser cutter", laser);
        r.SelfBookingEveryone = false;
        r.Roles.Add(new ResourceRole { RoleId = self, Kind = ResourceRoleKind.SelfBooking });
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = staff, ScheduleId = _lab });
        await SaveAsync(r);

        foreach (var role in new[] { laser, staff, self })
        {
            var result = await _roles.DeleteAsync(Admin, role);
            Assert.Equal([RoleIssueCodes.RoleUsedByResource], result.Errors);
            Assert.Equal("Laser cutter", result.Detail);
        }

        Assert.True((await _roles.DeleteAsync(Admin, unused)).Succeeded);

        // The race fallback in RoleService relies on the restricting foreign key raising a DbException.
        var db = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => db.Roles.Where(x => x.Id == laser).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Check_booking_with_unknown_user()
    {
        await InitAsync();
        var r = New("Printer");
        r.SelfBookingEveryone = true;
        var id = await SaveAsync(r);
        var start = Monday.AddHours(13);
        Assert.Equal([BookingViolation.UserNotFound], await _service.CheckBookingAsync("missing", "missing", id, start, start.AddHours(1), null));
        Assert.Equal([BookingViolation.UserNotFound], await _service.CheckBookingAsync(_admin.Id, "missing", id, start, start.AddHours(1), null));
    }
}
