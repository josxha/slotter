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
    private int _group;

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
        _group = await TestGroups.IdAsync(_scope.ServiceProvider);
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
        var r = ResourceRulesTests.Valid(name, _group);
        r.DefaultScheduleId = _lab;
        r.BookableByAll = accessRoles.Length == 0;
        r.OwnAccessRoles.AddRange(accessRoles.Select(id => new ResourceRole { RoleId = id }));
        return r;
    }

    private async Task<int> CreateOptionAsync(string name, params ResourceOptionValue[] values)
    {
        var options = _scope.ServiceProvider.GetRequiredService<ResourceOptionService>();
        var result = await options.SaveAsync(Admin, new ResourceOption { Name = name, Values = values.ToList() });
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    private static List<BookingViolation>? Codes(List<BookingIssue>? issues) => issues?.Select(i => i.Violation).ToList();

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
        var groups = _scope.ServiceProvider.GetRequiredService<ResourceGroupService>();
        var cutting = (await groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = _lab, Name = "Laser cutting" })).Id!.Value;
        var printing = (await groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = _lab, Name = "3D printing" })).Id!.Value;
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "Acrylic", Price = 2m });
        var finish = await CreateOptionAsync("Finish", new ResourceOptionValue { Name = "Engraving" });

        var r = New("Laser cutter", laser);
        r.GroupId = cutting;
        r.Options.Add(new ResourceOptionAssignment { OptionId = material, Required = true });
        r.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = staff, ScheduleId = staffHours });
        var id = await SaveAsync(r);
        var printer = New("Prusa MK4");
        printer.Price = 1m;
        printer.GroupId = printing;
        await SaveAsync(printer);
        await SaveAsync(New("Coffee machine"));

        var loaded = (await _service.GetAsync(id))!;
        Assert.Equal("Acrylic", loaded.Options.Single().Option!.Values.Single().Name);
        loaded.Price = 6m;
        loaded.Options.Single().Required = false;
        loaded.Options.Add(new ResourceOptionAssignment { OptionId = finish });
        await SaveAsync(loaded);

        var reloaded = (await _service.GetAsync(id))!;
        Assert.Equal(6m, reloaded.Price);
        Assert.Equal([("Finish", false), ("Material", false)], reloaded.Options.Select(o => (o.Option!.Name, o.Required)));
        Assert.Equal(cutting, reloaded.GroupId);
        Assert.Equal(staffHours, reloaded.RoleSchedules.Single().ScheduleId);

        var list = await _service.GetAllAsync();
        Assert.Equal(["Prusa MK4", "Coffee machine", "Laser cutter"], list.Select(x => x.Name));
        Assert.Equal(["3D printing", TestGroups.Name, "Laser cutting"], list.Select(x => x.Group));
        Assert.True(list[0].BookableByAll);
        Assert.Equal(["Laser"], list[2].AccessRoles);
        Assert.Equal("Lab", list[2].DefaultSchedule);

        var events = (await _f.EventsAsync()).Where(e => e.Category == EventCategory.Resources).Select(e => e.Type)
            .Where(t => t is EventTypes.Resources.Created or EventTypes.Resources.Changed).ToList();
        Assert.Equal([EventTypes.Resources.Created, EventTypes.Resources.Created, EventTypes.Resources.Created, EventTypes.Resources.Changed], events);
    }

    [Fact]
    public async Task Copy_saves_a_new_resource_with_all_settings_and_leaves_the_original()
    {
        await InitAsync();
        var laser = await CreateRoleAsync("Laser");
        var staff = await CreateRoleAsync("Staff");
        var staffHours = await CreateScheduleAsync("Staff hours");
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "Acrylic", Price = 2m });
        var r = New("Laser cutter", laser);
        r.Price = 5m;
        r.MinDurationMinutes = 60;
        r.Options.Add(new ResourceOptionAssignment { OptionId = material, Required = true });
        r.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = staff, ScheduleId = staffHours });
        var id = await SaveAsync(r);

        var copyId = await SaveAsync((await _service.GetAsync(id))!.CopyAsNew("Laser cutter 2"));

        var original = (await _service.GetAsync(id))!;
        var copy = (await _service.GetAsync(copyId))!;
        Assert.NotEqual(id, copyId);
        Assert.Equal(("Laser cutter", "Laser cutter 2"), (original.Name, copy.Name));
        Assert.Equal((5m, 1, 60, _lab), (copy.Price, copy.Instances, copy.MinDurationMinutes, copy.DefaultScheduleId));
        Assert.Equal([laser], copy.AccessRoleIds);
        Assert.Equal([(material, true)], copy.Options.Select(o => (o.OptionId, o.Required)));
        Assert.Equal([(staff, staffHours)], copy.RoleSchedules.Select(s => (s.RoleId, s.ScheduleId)));
        Assert.Equal([laser], original.AccessRoleIds);
        Assert.Single(original.Options);
    }

    [Fact]
    public async Task Copy_saves_a_new_option_with_values_and_roles()
    {
        await InitAsync();
        var staff = await CreateRoleAsync("Staff");
        var options = _scope.ServiceProvider.GetRequiredService<ResourceOptionService>();
        var id = await CreateOptionAsync("Material",
            new ResourceOptionValue { Name = "Acrylic", Price = 2m },
            new ResourceOptionValue { Name = "Wood", Price = -1m, UsableByAll = false, Roles = [new ResourceOptionValueRole { RoleId = staff }] });

        var result = await options.SaveAsync(Admin, (await options.GetAsync(id))!.CopyAsNew("Material 2"));

        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        var copy = (await options.GetAsync(result.Id!.Value))!;
        Assert.Equal("Material 2", copy.Name);
        Assert.Equal([("Acrylic", 2m, true, ""), ("Wood", -1m, false, staff)],
            copy.Values.OrderBy(v => v.Name).Select(v => (v.Name, v.Price, v.UsableByAll, string.Join(",", v.Roles.Select(r => r.RoleId)))));
        Assert.Equal(2, (await options.GetAsync(id))!.Values.Count);
    }

    [Fact]
    public async Task Two_replacing_options_are_rejected()
    {
        await InitAsync();
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "Resin", PriceMode = PriceMode.Replaces });
        var service = await CreateOptionAsync("Service level", new ResourceOptionValue { Name = "Express", PriceMode = PriceMode.Replaces });
        var r = New("Printer");
        r.Options.Add(new ResourceOptionAssignment { OptionId = material });
        r.Options.Add(new ResourceOptionAssignment { OptionId = service });
        var result = await _service.SaveAsync(Admin, r);
        Assert.Equal((ResourceIssueCodes.ReplacingOptionsConflict, ResourceFields.Options), (result.Errors.Single().Code, result.Errors.Single().Field));
    }

    [Fact]
    public async Task New_option_is_created_and_assigned_with_the_resource()
    {
        await InitAsync();
        var id = await SaveAsync(New("Laser cutter"));
        var r = (await _service.GetAsync(id))!;
        r.Price = 6m;
        r.NewOptions = [new NewResourceOption { Name = "Material", Values = ["Wood", "Acrylic"] }];
        Assert.True((await _service.SaveAsync(Admin, r)).Succeeded);

        var saved = (await _service.GetAsync(id))!;
        Assert.Equal(6m, saved.Price);
        var assignment = Assert.Single(saved.Options);
        Assert.False(assignment.Required);
        Assert.Equal("Material", assignment.Option!.Name);
        Assert.Equal([("Wood", 0m, true), ("Acrylic", 0m, true)],
            assignment.Option.Values.Select(v => (v.Name, v.Price, v.UsableByAll)));
        Assert.Contains(await _f.EventsAsync(), e => e.Type == EventTypes.Resources.OptionCreated && e.SubjectName == "Material");
    }

    [Fact]
    public async Task New_option_with_a_used_name_rejects_the_whole_save()
    {
        await InitAsync();
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA" });
        var id = await SaveAsync(New("Laser cutter"));
        var r = (await _service.GetAsync(id))!;
        r.Price = 6m;
        r.NewOptions = [new NewResourceOption { Name = "Colour", Values = ["Red"] }, new NewResourceOption { Name = " material ", Values = ["Wood"] }];
        var result = await _service.SaveAsync(Admin, r);

        Assert.Equal((ResourceIssueCodes.NameDuplicate, ResourceFields.NewOption(1)), (result.Errors.Single().Code, result.Errors.Single().Field));
        var saved = (await _service.GetAsync(id))!;
        Assert.Equal(5m, saved.Price);
        Assert.Empty(saved.Options);
        var options = _scope.ServiceProvider.GetRequiredService<ResourceOptionService>();
        Assert.Equal([material], (await options.GetAllAsync()).Select(o => o.Id));
    }

    [Fact]
    public async Task New_option_without_value_is_rejected()
    {
        await InitAsync();
        var r = New("Laser cutter");
        r.NewOptions = [new NewResourceOption { Name = "Material" }];
        var result = await _service.SaveAsync(Admin, r);
        Assert.Equal((ResourceIssueCodes.ValuesMissing, ResourceFields.NewOption(0)), (result.Errors.Single().Code, result.Errors.Single().Field));
        Assert.Empty(await _service.GetAllAsync());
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
        var c = New("C");
        c.GroupId = 999;
        Assert.Equal(ResourceIssueCodes.UnknownGroup, (await _service.SaveAsync(Admin, c)).Errors.Single().Code);
        var d = New("D");
        d.Options.Add(new ResourceOptionAssignment { OptionId = 999 });
        Assert.Equal(ResourceIssueCodes.UnknownOption, (await _service.SaveAsync(Admin, d)).Errors.Single().Code);
    }

    [Fact]
    public async Task Delete_removes_resource_keeps_options_and_records_event()
    {
        await InitAsync();
        var laser = await CreateRoleAsync("Laser");
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "Acrylic" });
        var r = New("Laser cutter", laser);
        r.Options.Add(new ResourceOptionAssignment { OptionId = material });
        var id = await SaveAsync(r);

        Assert.True((await _service.DeleteAsync(Admin, id)).Succeeded);
        Assert.Null(await _service.GetAsync(id));
        Assert.Equal(ResourceIssueCodes.ResourceNotFound, (await _service.DeleteAsync(Admin, id)).Errors.Single().Code);
        Assert.Contains(await _f.EventsAsync(), e => e.Type == EventTypes.Resources.Deleted && e.SubjectName == "Laser cutter");

        // Role is free again; the option remains and is free to delete.
        Assert.True((await _roles.DeleteAsync(Admin, laser)).Succeeded);
        var options = _scope.ServiceProvider.GetRequiredService<ResourceOptionService>();
        Assert.NotNull(await options.GetAsync(material));
        Assert.True((await options.DeleteAsync(Admin, material)).Succeeded);
    }

    [Fact]
    public async Task Check_booking_with_permissions_from_roles()
    {
        await InitAsync();
        var laser = await CreateRoleAsync("Laser");
        var members = await CreateRoleAsync("Members", Permissions.BookResources);
        var desk = await CreateRoleAsync("Desk", Permissions.BookForOthers);
        var supervisor = await CreateRoleAsync("Supervisor", Permissions.BookForOthers, Permissions.BookWithoutAccess);
        var resin = await CreateRoleAsync("Resin trained");
        var material = await CreateOptionAsync("Material",
            new ResourceOptionValue { Name = "PLA" },
            new ResourceOptionValue { Name = "Resin", UsableByAll = false, Roles = [new() { RoleId = resin }] });
        var r = New("Laser cutter", laser);
        r.Options.Add(new ResourceOptionAssignment { OptionId = material, Required = true });
        var id = await SaveAsync(r);
        var values = (await _service.GetAsync(id))!.Options.Single().Option!.Values;
        int[] pla = [values.Single(v => v.Name == "PLA").Id];
        int[] resinValue = [values.Single(v => v.Name == "Resin").Id];

        var anna = await _f.CreateUserAsync("anna");
        var ben = await _f.CreateUserAsync("ben");
        var carl = await _f.CreateUserAsync("carl");
        var sue = await _f.CreateUserAsync("sue");
        var dan = await _f.CreateUserAsync("dan");
        foreach (var (role, user) in new[] { (laser, anna), (members, anna), (members, ben), (desk, carl), (laser, carl), (supervisor, sue), (laser, dan) })
        {
            Assert.True((await _roles.AddMemberAsync(Admin, role, user.Id)).Succeeded);
        }

        var start = Monday.AddHours(13);
        var end = start.AddHours(1);
        Assert.Empty((await _service.CheckBookingAsync(anna.Id, anna.Id, id, start, end, pla))!);
        Assert.Equal([BookingViolation.OptionRequired], Codes(await _service.CheckBookingAsync(anna.Id, anna.Id, id, start, end, [])));
        Assert.Equal([BookingViolation.OptionValueNoPermission], Codes(await _service.CheckBookingAsync(anna.Id, anna.Id, id, start, end, resinValue)));
        Assert.Equal([BookingViolation.NoAccess], Codes(await _service.CheckBookingAsync(ben.Id, ben.Id, id, start, end, pla)));
        Assert.Empty((await _service.CheckBookingAsync(carl.Id, anna.Id, id, start, end, pla))!);
        // "Book for others" includes booking for oneself.
        Assert.Empty((await _service.CheckBookingAsync(carl.Id, carl.Id, id, start, end, pla))!);
        Assert.Equal([BookingViolation.SelfBookingNotAllowed], Codes(await _service.CheckBookingAsync(dan.Id, dan.Id, id, start, end, pla)));
        Assert.Equal([BookingViolation.NoAccess], Codes(await _service.CheckBookingAsync(carl.Id, ben.Id, id, start, end, pla)));
        Assert.Empty((await _service.CheckBookingAsync(sue.Id, ben.Id, id, start, end, resinValue))!);
        Assert.Contains(BookingViolation.NotAllowedForOthers, Codes(await _service.CheckBookingAsync(anna.Id, carl.Id, id, start, end, pla))!);
        Assert.Empty((await _service.CheckBookingAsync(_admin.Id, ben.Id, id, start, end, resinValue))!);
        Assert.Null(await _service.CheckBookingAsync(anna.Id, anna.Id, 999, start, end, pla));

        // Role change applies immediately.
        Assert.True((await _roles.AddMemberAsync(Admin, laser, ben.Id)).Succeeded);
        Assert.Empty((await _service.CheckBookingAsync(ben.Id, ben.Id, id, start, end, pla))!);
    }

    [Fact]
    public async Task Signed_in_users_role_grants_self_booking_and_access_to_every_user()
    {
        await InitAsync();
        var laser = await CreateRoleAsync("Laser");
        var printer = await SaveAsync(New("Printer"));
        var cutter = await SaveAsync(New("Laser cutter", laser));
        var desk = await SaveAsync(New("Desk", BuiltInRoles.SignedInUsersId));
        var material = await CreateOptionAsync("Material",
            new ResourceOptionValue { Name = "Resin", UsableByAll = false, Roles = [new() { RoleId = BuiltInRoles.SignedInUsersId }] });
        var withOption = New("Resin printer");
        withOption.Options.Add(new ResourceOptionAssignment { OptionId = material });
        var resinPrinter = await SaveAsync(withOption);
        int[] resin = [(await _service.GetAsync(resinPrinter))!.Options.Single().Option!.Values.Single().Id];
        var anna = await _f.CreateUserAsync("anna");
        var start = Monday.AddHours(13);
        var end = start.AddHours(1);
        Assert.Equal([BookingViolation.SelfBookingNotAllowed], Codes(await _service.CheckBookingAsync(anna.Id, anna.Id, printer, start, end, [])));

        Assert.True((await _roles.SaveAsync(Admin, BuiltInRoles.SignedInUsersId, Roles.SignedInUsers, [Permissions.BookResources])).Succeeded);

        Assert.Empty((await _service.CheckBookingAsync(anna.Id, anna.Id, printer, start, end, []))!);
        Assert.Empty((await _service.CheckBookingAsync(anna.Id, anna.Id, desk, start, end, []))!);
        Assert.Empty((await _service.CheckBookingAsync(anna.Id, anna.Id, resinPrinter, start, end, resin))!);
        Assert.Equal([BookingViolation.NoAccess], Codes(await _service.CheckBookingAsync(anna.Id, anna.Id, cutter, start, end, [])));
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
        r.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = staff, ScheduleId = earlyId });
        var id = await SaveAsync(r);
        var sam = await _f.CreateUserAsync("sam");
        Assert.True((await _roles.AddMemberAsync(Admin, staff, sam.Id)).Succeeded);

        // Staff books for sam: only sam's roles count for the schedules.
        Assert.Empty((await _service.CheckBookingAsync(_admin.Id, sam.Id, id, Monday.AddHours(12), Monday.AddHours(13), []))!);
        Assert.Equal([BookingViolation.OutsideOpeningHours],
            Codes(await _service.CheckBookingAsync(_admin.Id, sam.Id, id, Monday.AddHours(10), Monday.AddHours(11), [])));
    }

    [Fact]
    public async Task Schedule_used_by_resource_cannot_be_deleted()
    {
        await InitAsync();
        var staff = await CreateRoleAsync("Staff");
        var staffHours = await CreateScheduleAsync("Staff hours");
        var r = New("Printer");
        r.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = staff, ScheduleId = staffHours });
        await SaveAsync(r);
        await SaveAsync(New("Laser cutter"));

        var labResult = await _openingHours.DeleteAsync(Admin, _lab);
        var issue = labResult.Errors.Single();
        Assert.Equal(DeleteIssueCodes.ScheduleUsedByResource, issue.Code);
        // The test group uses the first schedule too.
        Assert.Equal("General, Laser cutter, Printer", issue.Args[1]);
        Assert.Equal(DeleteIssueCodes.ScheduleUsedByResource, (await _openingHours.DeleteAsync(Admin, staffHours)).Errors.Single().Code);
    }

    [Fact]
    public async Task Role_used_by_resource_cannot_be_deleted()
    {
        await InitAsync();
        var laser = await CreateRoleAsync("Laser");
        var staff = await CreateRoleAsync("Staff");
        var resin = await CreateRoleAsync("Resin trained");
        var unused = await CreateRoleAsync("Unused");
        var r = New("Laser cutter", laser);
        r.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = staff, ScheduleId = _lab });
        await SaveAsync(r);
        await CreateOptionAsync("Material", new ResourceOptionValue { Name = "Resin", UsableByAll = false, Roles = [new() { RoleId = resin }] });

        foreach (var role in new[] { laser, staff })
        {
            var result = await _roles.DeleteAsync(Admin, role);
            Assert.Equal([RoleIssueCodes.RoleUsedByResource], result.Errors);
            Assert.Equal("Laser cutter", result.Detail);
        }

        var valueResult = await _roles.DeleteAsync(Admin, resin);
        Assert.Equal([RoleIssueCodes.RoleUsedByResource], valueResult.Errors);
        Assert.Equal("Material: Resin", valueResult.Detail);

        Assert.True((await _roles.DeleteAsync(Admin, unused)).Succeeded);

        // The race fallback in RoleService relies on the restricting foreign key raising a DbException.
        var db = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => db.Roles.Where(x => x.Id == laser).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Check_booking_with_unknown_user()
    {
        await InitAsync();
        var id = await SaveAsync(New("Printer"));
        var start = Monday.AddHours(13);
        Assert.Equal([BookingViolation.UserNotFound], Codes(await _service.CheckBookingAsync("missing", "missing", id, start, start.AddHours(1), [])));
        Assert.Equal([BookingViolation.UserNotFound], Codes(await _service.CheckBookingAsync(_admin.Id, "missing", id, start, start.AddHours(1), [])));
    }

    [Fact]
    public async Task Two_options_with_booking_rules_are_rejected()
    {
        await InitAsync();
        var bookingType = await CreateOptionAsync("Booking type", new ResourceOptionValue { Name = "Lending", SlotMinutes = 1440 });
        var service = await CreateOptionAsync("Service", new ResourceOptionValue { Name = "Week", SlotMinutes = 1440 });
        var r = New("Sewing machine");
        r.Options.Add(new ResourceOptionAssignment { OptionId = bookingType });
        r.Options.Add(new ResourceOptionAssignment { OptionId = service });
        var result = await _service.SaveAsync(Admin, r);
        Assert.Equal((ResourceIssueCodes.BookingRuleOptionsConflict, ResourceFields.Options), (result.Errors.Single().Code, result.Errors.Single().Field));
    }

    [Fact]
    public async Task Value_slot_length_must_be_a_multiple_of_the_resource_slot_length()
    {
        await InitAsync();
        var bookingType = await CreateOptionAsync("Booking type", new ResourceOptionValue { Name = "Lending", SlotMinutes = 90 });
        var r = New("Sewing machine");
        r.SlotMinutes = 60;
        r.Options.Add(new ResourceOptionAssignment { OptionId = bookingType });
        var result = await _service.SaveAsync(Admin, r);
        Assert.Equal((ResourceIssueCodes.ValueSlotNotMultiple, "Lending"), (result.Errors.Single().Code, result.Errors.Single().Args[0]));

        r.SlotMinutes = 30;
        Assert.True((await _service.SaveAsync(Admin, r)).Succeeded);
    }

    private async Task<int> MemberAsync(string name, int setId) =>
        await SaveAsync(new Resource { Name = name, Kind = ResourceKind.Member, SetId = setId });

    private async Task<Resource> LoadAsync(int id) => (await _service.GetAsync(id))!;

    [Fact]
    public async Task Set_counts_its_members_and_members_take_its_group()
    {
        await InitAsync();
        var groups = _scope.ServiceProvider.GetRequiredService<ResourceGroupService>();
        var printing = (await groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = _lab, Name = "3D printing" })).Id!.Value;
        var set = New("Prusa MK4");
        set.Kind = ResourceKind.Set;
        var setId = await SaveAsync(set);
        Assert.Equal(0, (await LoadAsync(setId)).Instances);

        var left = await MemberAsync("Prusa MK4 Left", setId);
        var right = await MemberAsync("Prusa MK4 Right", setId);
        Assert.Equal(2, (await LoadAsync(setId)).Instances);
        Assert.Equal((ResourceKind.Member, setId, _group, 1), ((await LoadAsync(left)).Kind, (await LoadAsync(left)).SetId, (await LoadAsync(left)).GroupId, (await LoadAsync(left)).Instances));

        var loadedSet = await LoadAsync(setId);
        loadedSet.GroupId = printing;
        await SaveAsync(loadedSet);
        Assert.Equal(printing, (await LoadAsync(right)).GroupId);
        Assert.Equal(2, (await LoadAsync(setId)).Instances);

        var leaving = await LoadAsync(left);
        leaving.Kind = ResourceKind.Single;
        await SaveAsync(leaving);
        var single = await LoadAsync(left);
        Assert.Equal((ResourceKind.Single, (int?)null, 1), (single.Kind, single.SetId, single.Instances));
        Assert.Equal(1, (await LoadAsync(setId)).Instances);

        Assert.True((await _service.DeleteAsync(Admin, right)).Succeeded);
        Assert.Equal(0, (await LoadAsync(setId)).Instances);

        var list = await _service.GetAllAsync();
        Assert.Contains(list, r => r.Id == setId && r.Kind == ResourceKind.Set);
    }

    [Fact]
    public async Task Members_follow_their_set_in_the_list()
    {
        await InitAsync();
        var set = New("Prusa MK4");
        set.Kind = ResourceKind.Set;
        var setId = await SaveAsync(set);
        await MemberAsync("Prusa MK4 Right", setId);
        await MemberAsync("Prusa MK4 Left", setId);
        await SaveAsync(New("Laser cutter"));

        var list = await _service.GetAllAsync();
        Assert.Equal(["Laser cutter", "Prusa MK4", "Prusa MK4 Left", "Prusa MK4 Right"], list.Select(r => r.Name));
        Assert.Equal("Prusa MK4", list[2].Set);
    }

    [Fact]
    public async Task Member_needs_a_set_and_has_no_options_or_fields()
    {
        await InitAsync();
        var set = New("Prusa MK4");
        set.Kind = ResourceKind.Set;
        var setId = await SaveAsync(set);
        var single = await SaveAsync(New("Laser cutter"));
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA" });

        Assert.Equal(ResourceIssueCodes.SetRequired,
            (await _service.SaveAsync(Admin, new Resource { Name = "Left", Kind = ResourceKind.Member })).Errors.Single().Code);
        Assert.Equal(ResourceIssueCodes.SetRequired,
            (await _service.SaveAsync(Admin, new Resource { Name = "Left", Kind = ResourceKind.Member, SetId = single })).Errors.Single().Code);
        var withOption = new Resource { Name = "Left", Kind = ResourceKind.Member, SetId = setId };
        withOption.Options.Add(new ResourceOptionAssignment { OptionId = material });
        var result = await _service.SaveAsync(Admin, withOption);
        Assert.Equal((ResourceIssueCodes.MemberSettings, ResourceFields.Options), (result.Errors.Single().Code, result.Errors.Single().Field));
        var withField = new Resource { Name = "Left", Kind = ResourceKind.Member, SetId = setId };
        withField.FieldAssignments.Add(new Slotter.Bookings.BookingFieldAssignment { Field = new Slotter.Bookings.BookingField { Name = "Note", Label = "Note" } });
        Assert.Equal(ResourceIssueCodes.MemberSettings, (await _service.SaveAsync(Admin, withField)).Errors.Single().Code);

        var member = new Resource { Name = "Left", Kind = ResourceKind.Member, SetId = setId, Overrides = ResourceOverrides.Price };
        member.Own.Price = 9m;
        var loaded = await LoadAsync(await SaveAsync(member));
        Assert.Equal(ResourceOverrides.None, loaded.Overrides);
    }

    [Fact]
    public async Task Set_with_members_keeps_its_kind_and_is_not_deleted()
    {
        await InitAsync();
        var set = New("Prusa MK4");
        set.Kind = ResourceKind.Set;
        var setId = await SaveAsync(set);
        await MemberAsync("Prusa MK4 Left", setId);

        var loaded = await LoadAsync(setId);
        loaded.Kind = ResourceKind.Single;
        Assert.Equal(ResourceIssueCodes.SetHasMembers, (await _service.SaveAsync(Admin, loaded)).Errors.Single().Code);
        Assert.Equal(ResourceIssueCodes.SetHasMembers, (await _service.DeleteAsync(Admin, setId)).Errors.Single().Code);
        Assert.Equal(ResourceKind.Set, (await LoadAsync(setId)).Kind);
    }

    [Fact]
    public async Task Member_moved_to_another_set_changes_both_counts()
    {
        await InitAsync();
        var first = New("Prusa MK4");
        first.Kind = ResourceKind.Set;
        var firstId = await SaveAsync(first);
        var second = New("Bambu X1");
        second.Kind = ResourceKind.Set;
        var secondId = await SaveAsync(second);
        var member = await MemberAsync("Printer A", firstId);
        await MemberAsync("Printer B", firstId);

        var moving = await LoadAsync(member);
        moving.SetId = secondId;
        await SaveAsync(moving);

        Assert.Equal((1, 1), ((await LoadAsync(firstId)).Instances, (await LoadAsync(secondId)).Instances));
    }

    [Fact]
    public async Task Resource_with_upcoming_bookings_does_not_become_a_member()
    {
        await InitAsync();
        var set = New("Lasers");
        set.Kind = ResourceKind.Set;
        var setId = await SaveAsync(set);
        var laser = await SaveAsync(New("Laser cutter"));
        var past = await SaveAsync(New("Old laser"));
        await using (var db = await _scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            db.Bookings.Add(new Slotter.Bookings.Booking { ResourceId = laser, UserId = _admin.Id, Start = new(2099, 1, 5, 13, 0, 0), End = new(2099, 1, 5, 14, 0, 0) });
            db.Bookings.Add(new Slotter.Bookings.Booking { ResourceId = past, UserId = _admin.Id, Start = new(2020, 1, 6, 13, 0, 0), End = new(2020, 1, 6, 14, 0, 0) });
            await db.SaveChangesAsync();
        }

        var booked = await LoadAsync(laser);
        booked.Kind = ResourceKind.Member;
        booked.SetId = setId;
        Assert.Equal(ResourceIssueCodes.HasUpcomingBookings, (await _service.SaveAsync(Admin, booked)).Errors.Single().Code);

        var asSet = await LoadAsync(laser);
        asSet.Kind = ResourceKind.Set;
        Assert.Equal(ResourceIssueCodes.HasUpcomingBookings, (await _service.SaveAsync(Admin, asSet)).Errors.Single().Code);

        var old = await LoadAsync(past);
        old.Kind = ResourceKind.Member;
        old.SetId = setId;
        await SaveAsync(old);
        Assert.Equal(1, (await LoadAsync(setId)).Instances);
    }

    [Fact]
    public async Task Members_and_sets_without_members_are_not_bookable()
    {
        await InitAsync();
        var set = New("Prusa MK4");
        set.Kind = ResourceKind.Set;
        var setId = await SaveAsync(set);
        var (start, end) = (Monday.AddHours(13), Monday.AddHours(14));
        Assert.Equal([BookingViolation.NotBookable], Codes(await _service.CheckBookingAsync(_admin.Id, _admin.Id, setId, start, end, [])));

        var member = await MemberAsync("Prusa MK4 Left", setId);
        Assert.Equal([BookingViolation.NotBookable], Codes(await _service.CheckBookingAsync(_admin.Id, _admin.Id, member, start, end, [])));
        Assert.Empty((await _service.CheckBookingAsync(_admin.Id, _admin.Id, setId, start, end, []))!);
    }
}
