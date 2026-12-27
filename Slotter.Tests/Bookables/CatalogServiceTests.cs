using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Bookables;

public sealed class CatalogServiceTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;
    private readonly ResourceGroupService _groups;
    private readonly ResourceOptionService _options;
    private readonly ResourceService _resources;
    private ApplicationUser _admin = null!;
    private int _lab;

    public CatalogServiceTests()
    {
        _scope = _f.Services.CreateScope();
        _groups = _scope.ServiceProvider.GetRequiredService<ResourceGroupService>();
        _options = _scope.ServiceProvider.GetRequiredService<ResourceOptionService>();
        _resources = _scope.ServiceProvider.GetRequiredService<ResourceService>();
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
        var openingHours = _scope.ServiceProvider.GetRequiredService<OpeningHoursService>();
        _lab = (await openingHours.SaveAsync(Admin, new OpeningHoursSchedule { Name = "Lab" })).Id!.Value;
    }

    private async Task<int> CreateResourceAsync(string name, int? groupId = null, params int[] optionIds)
    {
        var r = ResourceRulesTests.Valid(name);
        r.DefaultScheduleId = _lab;
        r.GroupId = groupId ?? await TestGroups.IdAsync(_scope.ServiceProvider);
        r.Options.AddRange(optionIds.Select(id => new ResourceOptionAssignment { OptionId = id }));
        var result = await _resources.SaveAsync(Admin, r);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    private async Task<int> CreateOptionAsync(string name, params ResourceOptionValue[] values)
    {
        var result = await _options.SaveAsync(Admin, new ResourceOption { Name = name, Values = values.ToList() });
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Groups_list_with_counts_and_reject_duplicates()
    {
        await InitAsync();
        var printing = (await _groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = _lab, Name = "3D printing" })).Id!.Value;
        var cutting = (await _groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = _lab, Name = "Laser cutting" })).Id!.Value;
        await CreateResourceAsync("Prusa MK4", printing);
        await CreateResourceAsync("Bambu X1", printing);
        await CreateResourceAsync("Laser cutter", cutting);

        Assert.Equal([("3D printing", 2), ("Laser cutting", 1)], (await _groups.GetAllAsync()).Select(g => (g.Name, g.ResourceCount)));

        var duplicate = await _groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = _lab, Name = " 3d PRINTING " });
        Assert.Equal(ResourceIssueCodes.NameDuplicate, duplicate.Errors.Single().Code);

        var group = (await _groups.GetAsync(cutting))!;
        group.Description = "CO2 lasers";
        Assert.True((await _groups.SaveAsync(Admin, group)).Succeeded);
        Assert.Equal("CO2 lasers", (await _groups.GetAsync(cutting))!.Description);
    }

    [Fact]
    public async Task Unknown_or_invalid_groups_and_options_are_refused()
    {
        await InitAsync();

        Assert.NotEmpty((await _groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = _lab, Name = " " })).Errors);
        Assert.Equal(ResourceIssueCodes.GroupNotFound, Assert.Single((await _groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = _lab, Id = 999, Name = "x" })).Errors).Code);
        Assert.Equal(ResourceIssueCodes.GroupNotFound, Assert.Single((await _groups.DeleteAsync(Admin, 999)).Errors).Code);
        Assert.Equal(ResourceIssueCodes.OptionNotFound,
            Assert.Single((await _options.SaveAsync(Admin, new ResourceOption { Id = 999, Name = "x", Values = [new ResourceOptionValue { Name = "a" }] })).Errors).Code);
        Assert.Equal(ResourceIssueCodes.OptionNotFound, Assert.Single((await _options.DeleteAsync(Admin, 999)).Errors).Code);
    }

    [Fact]
    public async Task Group_in_use_cannot_be_deleted()
    {
        await InitAsync();
        var printing = (await _groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = _lab, Name = "3D printing" })).Id!.Value;
        var old = (await _groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = _lab, Name = "Old machines" })).Id!.Value;
        await CreateResourceAsync("Prusa MK4", printing);

        var result = await _groups.DeleteAsync(Admin, printing);
        Assert.Equal(ResourceIssueCodes.GroupInUse, result.Errors.Single().Code);
        Assert.Equal("Prusa MK4", result.Errors.Single().Args[1]);
        Assert.True((await _groups.DeleteAsync(Admin, old)).Succeeded);
        Assert.Equal(ResourceIssueCodes.GroupNotFound, (await _groups.DeleteAsync(Admin, old)).Errors.Single().Code);

        var types = (await _f.EventsAsync()).Where(e => e.SubjectType == SubjectTypes.ResourceGroup).Select(e => e.Type).ToList();
        Assert.Equal([EventTypes.Resources.GroupCreated, EventTypes.Resources.GroupCreated, EventTypes.Resources.GroupDeleted], types);
    }

    [Fact]
    public async Task Option_values_keep_ids_and_roles_are_synced()
    {
        await InitAsync();
        var roles = _f.Roles(_scope);
        var resin = (await roles.SaveAsync(Admin, null, "Resin trained", [])).Id!;
        var id = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA", Price = 0.5m });

        var option = (await _options.GetAsync(id))!;
        var plaId = option.Values.Single().Id;
        option.Values.Add(new ResourceOptionValue { Name = "Resin", UsableByAll = false, Roles = [new() { RoleId = resin }] });
        Assert.True((await _options.SaveAsync(Admin, option)).Succeeded);

        var reloaded = (await _options.GetAsync(id))!;
        Assert.Equal(plaId, reloaded.Values[0].Id);
        Assert.Equal([resin], reloaded.Values[1].Roles.Select(r => r.RoleId));

        reloaded.Values.RemoveAt(0);
        reloaded.Values[0].UsableByAll = true;
        Assert.True((await _options.SaveAsync(Admin, reloaded)).Succeeded);
        var final = (await _options.GetAsync(id))!;
        Assert.Equal("Resin", final.Values.Single().Name);
        Assert.Empty(final.Values.Single().Roles);

        var summary = (await _options.GetAllAsync()).Single();
        Assert.Equal(("Material", 0), (summary.Name, summary.ResourceCount));

        var types = (await _f.EventsAsync()).Where(e => e.SubjectType == SubjectTypes.ResourceOption).Select(e => e.Type).ToList();
        Assert.Equal([EventTypes.Resources.OptionCreated, EventTypes.Resources.OptionChanged, EventTypes.Resources.OptionChanged], types);
    }

    [Fact]
    public async Task Option_values_can_swap_names_in_one_save()
    {
        await InitAsync();
        var id = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA" }, new ResourceOptionValue { Name = "rPLA" });
        var option = (await _options.GetAsync(id))!;
        var ids = option.Values.Select(v => v.Id).ToList();
        option.Values[0].Name = "rPLA";
        option.Values[1].Name = "PLA";
        Assert.True((await _options.SaveAsync(Admin, option)).Succeeded);

        var reloaded = (await _options.GetAsync(id))!;
        Assert.Equal([(ids[0], "rPLA", "RPLA"), (ids[1], "PLA", "PLA")], reloaded.Values.Select(v => (v.Id, v.Name, v.NormalizedName)));
    }

    [Fact]
    public async Task Option_rejects_duplicate_name_and_unknown_role()
    {
        await InitAsync();
        await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA" });
        Assert.Equal(ResourceIssueCodes.NameDuplicate,
            (await _options.SaveAsync(Admin, new ResourceOption { Name = "material", Values = [new() { Name = "x" }] })).Errors.Single().Code);
        Assert.Equal(ResourceIssueCodes.UnknownRole,
            (await _options.SaveAsync(Admin, new ResourceOption
            {
                Name = "Finish",
                Values = [new() { Name = "x", UsableByAll = false, Roles = [new() { RoleId = "missing" }] }],
            })).Errors.Single().Code);
    }

    [Fact]
    public async Task Options_with_the_same_display_name_may_exist_but_not_on_one_resource()
    {
        await InitAsync();
        var pla = await _options.SaveAsync(Admin, new ResourceOption { Name = "Material (PLA)", DisplayName = "Material", Values = [new() { Name = "PLA" }] });
        var resin = await _options.SaveAsync(Admin, new ResourceOption { Name = "Material (resin)", DisplayName = "Material", Values = [new() { Name = "Resin" }] });
        var finish = await CreateOptionAsync("Finish", new ResourceOptionValue { Name = "Matte" });
        Assert.True(pla.Succeeded && resin.Succeeded);
        Assert.Equal([("Finish", null), ("Material (PLA)", "Material"), ("Material (resin)", "Material")],
            (await _options.GetAllAsync()).Select(o => (o.Name, o.DisplayName)));

        var r = ResourceRulesTests.Valid("Printer");
        r.DefaultScheduleId = _lab;
        r.GroupId = await TestGroups.IdAsync(_scope.ServiceProvider);
        r.Options.AddRange([new ResourceOptionAssignment { OptionId = pla.Id!.Value }, new ResourceOptionAssignment { OptionId = resin.Id!.Value }]);
        var both = await _resources.SaveAsync(Admin, r);
        Assert.Equal((ResourceIssueCodes.OptionShownNameDuplicate, ResourceFields.Options), (both.Errors.Single().Code, both.Errors.Single().Field));
        Assert.Equal(["Material", "English"], both.Errors.Single().Args.Select(a => a.ToString()));

        await CreateResourceAsync("Prusa MK4", null, pla.Id!.Value, finish);
        var option = (await _options.GetAsync(finish))!;
        option.DisplayName = "material";
        var renamed = await _options.SaveAsync(Admin, option);
        Assert.Equal((ResourceIssueCodes.OptionShownNameConflict, ResourceFields.DisplayName, "Prusa MK4"),
            (renamed.Errors.Single().Code, renamed.Errors.Single().Field, renamed.Errors.Single().Args.Single()));

        // A clash of a translation is reported at that translation.
        option = (await _options.GetAsync(finish))!;
        option.Translations["de"] = new Slotter.Localization.ContentTranslation(" MATERIAL");
        var translated = await _options.SaveAsync(Admin, option);
        Assert.Equal((ResourceIssueCodes.OptionShownNameConflict, $"{ResourceFields.DisplayName}:de"),
            (translated.Errors.Single().Code, translated.Errors.Single().Field));
    }

    [Fact]
    public async Task Option_in_use_cannot_be_deleted()
    {
        await InitAsync();
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA" });
        await CreateResourceAsync("Prusa MK4", null, material);
        await CreateResourceAsync("Bambu X1", null, material);

        var result = await _options.DeleteAsync(Admin, material);
        Assert.Equal(ResourceIssueCodes.OptionInUse, result.Errors.Single().Code);
        Assert.Equal("Bambu X1, Prusa MK4", result.Errors.Single().Args[1]);
        Assert.Equal(2, (await _options.GetAllAsync()).Single().ResourceCount);
    }

    [Fact]
    public async Task Adding_a_replacing_value_is_rejected_when_a_resource_has_another_replacing_option()
    {
        await InitAsync();
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "Resin", PriceMode = PriceMode.Replaces });
        var service = await CreateOptionAsync("Service level", new ResourceOptionValue { Name = "Normal" });
        await CreateResourceAsync("Printer", null, material, service);

        var option = (await _options.GetAsync(service))!;
        option.Values.Add(new ResourceOptionValue { Name = "Express", PriceMode = PriceMode.Replaces });
        var result = await _options.SaveAsync(Admin, option);
        Assert.Equal((ResourceIssueCodes.ReplacingOptionsConflict, "Printer"), (result.Errors.Single().Code, result.Errors.Single().Args[0]));
    }

    [Fact]
    public async Task Value_booking_rules_are_stored_and_listed()
    {
        await InitAsync();
        var id = await CreateOptionAsync("Booking type", new ResourceOptionValue { Name = "On site" },
            new ResourceOptionValue { Name = "Lending", SlotMinutes = 1440, MinDurationMinutes = 2880, EndRule = EndRule.EndInLaterOpening });

        var lending = (await _options.GetAsync(id))!.Values.Single(v => v.Name == "Lending");
        Assert.Equal((1440, 2880, EndRule.EndInLaterOpening), (lending.SlotMinutes, lending.MinDurationMinutes, lending.EndRule));
        var listed = (await _options.GetAllAsync()).Single().Values;
        Assert.Equal([(null, null, null), (1440, 2880, EndRule.EndInLaterOpening)],
            listed.Select(v => (v.SlotMinutes, v.MinDurationMinutes, v.EndRule)));
    }

    [Fact]
    public async Task Value_slot_length_off_the_grid_of_a_resource_is_rejected()
    {
        await InitAsync();
        var bookingType = await CreateOptionAsync("Booking type", new ResourceOptionValue { Name = "Lending", SlotMinutes = 1440 });
        await CreateResourceAsync("Sewing machine", null, bookingType);

        var option = (await _options.GetAsync(bookingType))!;
        option.Values[0].SlotMinutes = 45;
        var result = await _options.SaveAsync(Admin, option);
        Assert.Equal((ResourceIssueCodes.OptionSlotNotMultiple, "Sewing machine"), (result.Errors.Single().Code, result.Errors.Single().Args[0]));
    }

    [Fact]
    public async Task Booking_rules_are_rejected_when_a_resource_has_another_option_with_booking_rules()
    {
        await InitAsync();
        var bookingType = await CreateOptionAsync("Booking type", new ResourceOptionValue { Name = "Lending", SlotMinutes = 1440 });
        var service = await CreateOptionAsync("Service", new ResourceOptionValue { Name = "Normal" });
        await CreateResourceAsync("Sewing machine", null, bookingType, service);

        var option = (await _options.GetAsync(service))!;
        option.Values.Add(new ResourceOptionValue { Name = "Late", EndRule = EndRule.EndMayExceed });
        var result = await _options.SaveAsync(Admin, option);
        Assert.Equal((ResourceIssueCodes.OptionBookingRulesConflict, "Sewing machine"), (result.Errors.Single().Code, result.Errors.Single().Args[0]));
    }

    [Fact]
    public async Task Option_values_are_kept_in_the_saved_order()
    {
        await InitAsync();
        var id = await CreateOptionAsync("Material",
            new ResourceOptionValue { Name = "PLA" }, new ResourceOptionValue { Name = "PETG" }, new ResourceOptionValue { Name = "Resin" });
        var option = (await _options.GetAsync(id))!;
        option.Values = [option.Values[2], option.Values[0], option.Values[1]];
        Assert.True((await _options.SaveAsync(Admin, option)).Succeeded);

        Assert.Equal(["Resin", "PLA", "PETG"], (await _options.GetAsync(id))!.Values.Select(v => v.Name));
        Assert.Equal(["Resin", "PLA", "PETG"], (await _options.GetAllAsync()).Single().Values.Select(v => v.Name));
        var resource = (await _resources.GetAsync(await CreateResourceAsync("Prusa MK4", null, id)))!;
        Assert.Equal(["Resin", "PLA", "PETG"], resource.Options.Single().Option!.Values.Select(v => v.Name));
        Assert.Equal(["Resin", "PLA", "PETG"], (await _options.GetAsync(id))!.CopyAsNew("Copy").Values.OrderBy(v => v.Position).Select(v => v.Name));
    }

    /// <summary>Values stored before positions existed all have position 0 and keep their creation order.</summary>
    [Fact]
    public async Task Option_values_with_equal_positions_keep_their_creation_order()
    {
        await InitAsync();
        var id = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA" }, new ResourceOptionValue { Name = "Resin" });
        using (var scope = _f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            foreach (var value in db.ResourceOptionValues)
            {
                value.Position = 0;
            }

            await db.SaveChangesAsync();
        }

        Assert.Equal(["PLA", "Resin"], (await _options.GetAsync(id))!.Values.Select(v => v.Name));
    }
}
