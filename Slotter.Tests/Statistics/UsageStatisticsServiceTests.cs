using Slotter.Tests.Bookables;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Payments;
using Slotter.Statistics;
using Slotter.Tests.Bookings;
using Slotter.Users;

namespace Slotter.Tests.Statistics;

/// <summary>Usage statistics over the database (usage-statistics). Bookings are made in the week of Monday 2027-01-04.</summary>
public sealed class UsageStatisticsServiceTests : BookingTestBase
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en");
    private static readonly DateOnly Week = DateOnly.FromDateTime(Monday);

    private readonly UsageStatisticsService _statistics;

    public UsageStatisticsServiceTests() => _statistics = Scope.ServiceProvider.GetRequiredService<UsageStatisticsService>();

    private async Task<UsageStatistics> GetAsync(StatisticsQuery? query = null)
    {
        var result = await _statistics.GetAsync(Admin, query ?? new StatisticsQuery(Week, Week.AddDays(6)), En);
        Assert.True(result.Succeeded, result.Problem?.ToString());
        return result.Value!;
    }

    private async Task<int> GroupAsync(string name)
    {
        var result = await Scope.ServiceProvider.GetRequiredService<ResourceGroupService>().SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = Lab, Name = name });
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    private async Task<ApplicationDbContext> DbAsync() =>
        await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();

    [Fact]
    public async Task Requires_the_permission_and_covers_resources_without_booking_access()
    {
        await InitAsync();
        await CreateResourceAsync("Laser cutter", r =>
        {
            r.BookableByAll = false;
            r.OwnAccessRoles = [new ResourceRole { RoleId = StaffRole }];
        });

        var denied = await _statistics.GetAsync(P(Jdoe), new StatisticsQuery(), En);
        var export = await _statistics.ExportAsync(P(Jdoe), new StatisticsQuery(), En);

        Assert.Equal(StatisticsProblem.NotPermitted, denied.Problem);
        Assert.Equal(StatisticsProblem.NotPermitted, export.Problem);
        Assert.Contains("Laser cutter", (await GetAsync()).Resources.Select(r => r.Name));
    }

    [Fact]
    public async Task Default_and_invalid_period()
    {
        await InitAsync();
        F.Time.SetLocal(new DateTime(2026, 12, 24, 9, 0, 0));

        var stats = await GetAsync(new StatisticsQuery());
        var invalid = await _statistics.GetAsync(Admin, new StatisticsQuery(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 1)), En);

        Assert.Equal((new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 24)), (stats.From, stats.To));
        Assert.Equal(StatisticsProblem.InvalidPeriod, invalid.Problem);
        Assert.Equal(StatisticsProblem.InvalidPeriod, (await _statistics.GetAsync(Admin, new StatisticsQuery(null, DateOnly.MaxValue), En)).Problem);
        Assert.Equal(StatisticsProblem.PeriodTooLong,
            (await _statistics.GetAsync(Admin, new StatisticsQuery(new DateOnly(2016, 12, 23), new DateOnly(2026, 12, 24)), En)).Problem);
        Assert.True((await _statistics.GetAsync(Admin, new StatisticsQuery(new DateOnly(2016, 12, 24), new DateOnly(2026, 12, 24)), En)).Succeeded);
    }

    [Fact]
    public async Task Filters_on_dimensions_outside_the_scope_are_ignored()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var query = new StatisticsQuery(Week, Week.AddDays(6), null,
            new Dictionary<string, IReadOnlyList<string?>> { ["option:999"] = ["0.4 mm"] });

        Assert.Equal(1, (await GetAsync(query)).Total.Bookings);
        Assert.Single((await _statistics.ExportAsync(Admin, query, En)).Value!.Rows);
    }

    [Fact]
    public async Task Counts_bookings_that_start_in_the_period_and_are_not_cancelled()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => (r.Price, r.PriceUnit) = (10m, PriceUnit.Hour));
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "15:00"), laser);
        await BookAsync(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:30"), laser);
        var cancelled = await BookAsync(Jdoe, At(Monday.AddDays(2), "13:00"), At(Monday.AddDays(2), "14:00"), laser);
        Assert.True((await Bookings.CancelAsync(P(Jdoe), cancelled)).Succeeded);

        var stats = await GetAsync();
        var fromTuesday = await GetAsync(new StatisticsQuery(Week.AddDays(1), Week.AddDays(6)));

        Assert.Equal(new StatisticsMeasures(2, 3.5m, 35m), stats.Resources.Single().Measures);
        Assert.Equal(1, fromTuesday.Total.Bookings);
    }

    [Fact]
    public async Task Scope_group_or_resource_and_group_sums()
    {
        await InitAsync();
        var printers = await GroupAsync("3D printers");
        var prusa = await CreateResourceAsync("Prusa MK4", r => r.GroupId = printers);
        var bambu = await CreateResourceAsync("Bambu X1", r => r.GroupId = printers);
        var laser = await CreateResourceAsync("Laser cutter");
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "16:00"), prusa);
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "15:00"), bambu);
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var all = await GetAsync();
        var group = await GetAsync(new StatisticsQuery(Week, Week.AddDays(6), new StatisticsScope(printers)));
        var one = await GetAsync(new StatisticsQuery(Week, Week.AddDays(6), new StatisticsScope(ResourceId: laser)));
        var (groups, resources) = await _statistics.ScopesAsync();

        Assert.Equal([("3D printers", 5m), (TestGroups.Name, 1m)], all.Groups.Select(g => (g.Name, g.Measures.Hours)));
        Assert.Equal(["Bambu X1", "Prusa MK4"], group.Resources.Select(r => r.Name));
        Assert.Equal("Laser cutter", Assert.Single(one.Resources).Name);
        Assert.Equal(["3D printers", TestGroups.Name], groups.Select(g => g.Name));
        Assert.Equal(["Bambu X1", "Laser cutter", "Prusa MK4"], resources.Select(r => r.Name));
    }

    [Fact]
    public async Task Shared_field_is_one_dimension_and_fields_are_named_by_their_name()
    {
        await InitAsync();
        var fields = Scope.ServiceProvider.GetRequiredService<BookingFieldService>();
        var paidBy = (await fields.SaveAsync(Admin, new BookingField { Name = "Paid by", Label = "Paid by", Type = BookingAttributeType.Select, Choices = ["Team", "Cost centre"] })).Id!.Value;
        var groups = Scope.ServiceProvider.GetRequiredService<ResourceGroupService>();
        var printers = (await groups.SaveAsync(Admin, new ResourceGroup { Name = "3D printers", DefaultScheduleId = Lab, FieldAssignments = [new() { FieldId = paidBy }] })).Id!.Value;
        var lasers = (await groups.SaveAsync(Admin, new ResourceGroup { Name = "Laser cutters", DefaultScheduleId = Lab, FieldAssignments = [new() { FieldId = paidBy }] })).Id!.Value;
        var prusa = await CreateResourceAsync("Prusa MK4", r =>
        {
            r.GroupId = printers;
            r.FieldAssignments = TestFields.Assign(new BookingField { Name = "Purpose (printing)", Label = "Purpose", Type = BookingAttributeType.Select, Choices = ["Study"] });
        });
        var laser = await CreateResourceAsync("Laser cutter", r =>
        {
            r.GroupId = lasers;
            r.FieldAssignments = TestFields.Assign(new BookingField { Name = "Purpose (laser)", Label = "Purpose", Type = BookingAttributeType.Select, Choices = ["Research"] });
        });

        await BookAsync(Jdoe, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), prusa) with
        {
            Fields = new Dictionary<string, string?> { [$"field:{paidBy}"] = "Team" },
        });
        await BookAsync(Anna, Request(Anna, At(Monday, "13:00"), At(Monday, "14:00"), laser) with
        {
            Fields = new Dictionary<string, string?> { [$"field:{paidBy}"] = "Team" },
        });

        var stats = await GetAsync();

        Assert.Equal(["Paid by", "Purpose (laser)", "Purpose (printing)"], stats.Dimensions.Where(d => d.Kind == DimensionKind.Field).Select(d => d.Label));
        var key = StatisticsDimension.KeyOf(DimensionKind.Field, paidBy.ToString(CultureInfo.InvariantCulture));
        Assert.Equal([("Team", 2)], stats.Breakdowns[key].Select(v => (v.Value, v.Bookings)));
    }

    [Fact]
    public async Task Options_with_the_same_display_name_are_one_dimension()
    {
        await InitAsync();
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA" }, new ResourceOptionValue { Name = "TPU" });
        var noTpu = await CreateOptionAsync("Material (no TPU)", new ResourceOptionValue { Name = "PLA" });
        noTpu.DisplayName = "Material";
        Assert.True((await Scope.ServiceProvider.GetRequiredService<ResourceOptionService>().SaveAsync(Admin, noTpu)).Succeeded);
        var nozzle = await CreateOptionAsync("Nozzle", new ResourceOptionValue { Name = "0.4 mm" });
        var prusa = await CreateResourceAsync("Prusa MK4", r => r.Options = [new ResourceOptionAssignment { OptionId = material.Id }]);
        var mini = await CreateResourceAsync("Prusa Mini", r => r.Options =
            [new ResourceOptionAssignment { OptionId = noTpu.Id }, new ResourceOptionAssignment { OptionId = nozzle.Id }]);
        await BookAsync(Jdoe, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), prusa, material.Values.Single(v => v.Name == "PLA").Id));
        await BookAsync(Anna, Request(Anna, At(Monday, "13:00"), At(Monday, "15:00"), mini, noTpu.Values.Single().Id));
        await BookAsync(Jdoe, Request(Jdoe, At(Monday, "15:00"), At(Monday, "16:00"), prusa, material.Values.Single(v => v.Name == "TPU").Id));
        // A booking of an option no resource uses any more counts nowhere, although it was shown as "Material" too.
        var old = await CreateOptionAsync("Material (old)", new ResourceOptionValue { Name = "PLA" });
        old.DisplayName = "Material";
        Assert.True((await Scope.ServiceProvider.GetRequiredService<ResourceOptionService>().SaveAsync(Admin, old)).Succeeded);
        var ender = await CreateResourceAsync("Ender", r => r.Options = [new ResourceOptionAssignment { OptionId = old.Id }]);
        await BookAsync(Jdoe, Request(Jdoe, At(Monday, "16:00"), At(Monday, "17:00"), ender, old.Values.Single().Id));
        var stored = (await Resources.GetAsync(ender))!;
        stored.Options.Clear();
        Assert.True((await Resources.SaveAsync(Admin, stored)).Succeeded);

        var stats = await GetAsync();

        Assert.Equal(["Material", "Nozzle"], stats.Dimensions.Where(d => d.Kind == DimensionKind.Option).Select(d => d.Label));
        var key = StatisticsDimension.KeyOf(DimensionKind.Option, material.Id.ToString(CultureInfo.InvariantCulture));
        Assert.Equal([("PLA", 2), ("TPU", 1)], stats.Breakdowns[key].Select(v => (v.Value, v.Bookings)).OrderBy(v => v.Value));
    }

    [Fact]
    public async Task Dimensions_of_options_attributes_fields_and_user_attributes()
    {
        await InitAsync();
        F.Bookings.Attributes = BookingAttributeRulesTests.Definitions();
        var nozzle = await CreateOptionAsync("Nozzle", new ResourceOptionValue { Name = "0.4 mm" }, new ResourceOptionValue { Name = "0.6 mm" });
        var printers = await GroupAsync("3D printers");
        var prusa = await CreateResourceAsync("Prusa MK4", r =>
        {
            r.GroupId = printers;
            r.Options = [new ResourceOptionAssignment { OptionId = nozzle.Id }];
            r.FieldAssignments = TestFields.Assign([new BookingField { Name = "Material", Label = "Material", Type = BookingAttributeType.Select, Choices = ["PLA", "PETG"] }]);
        });
        var saw = await CreateResourceAsync("Band saw", r =>
            r.FieldAssignments = TestFields.Assign([new BookingField { Name = "Wood type", Label = "Wood type", Type = BookingAttributeType.Select, Choices = ["Oak"] }]));
        var material = (await Resources.GetAsync(prusa))!.FieldAssignments.Single().FieldId;
        await using (var db = await DbAsync())
        {
            db.UserAttributeValues.Add(new UserAttributeValue { UserId = Jdoe.Id, Key = "department", Value = "Physics" });
            await db.SaveChangesAsync();
        }

        var attributes = new Dictionary<string, string?> { ["terms"] = "true", ["paid-via"] = "cost-center" };
        var v04 = nozzle.Values.Single(v => v.Name == "0.4 mm").Id;
        var v06 = nozzle.Values.Single(v => v.Name == "0.6 mm").Id;
        await BookAsync(Jdoe, Request(Jdoe, At(Monday, "13:00"), At(Monday, "15:00"), prusa, v04) with
        {
            Attributes = attributes, Fields = new Dictionary<string, string?> { [$"field:{material}"] = "PLA" },
        });
        await BookAsync(Anna, Request(Anna, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), prusa, v06) with
        {
            Attributes = attributes,
        });
        await BookAsync(Anna, Request(Anna, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), saw) with { Attributes = attributes });

        var stats = await GetAsync(new StatisticsQuery(Week, Week.AddDays(6), new StatisticsScope(printers)));
        string Key(DimensionKind kind, object id) => StatisticsDimension.KeyOf(kind, Convert.ToString(id, CultureInfo.InvariantCulture)!);

        Assert.Equal(["Nozzle", "I accept the terms of use", "Paid via", "Material", "Department"],
            stats.Dimensions.Select(d => d.Label));
        Assert.Equal([("0.4 mm", 1, 2m), ("0.6 mm", 1, 1m)],
            stats.Breakdowns[Key(DimensionKind.Option, nozzle.Id)].Select(v => (v.Label!, v.Bookings, v.Hours)));
        Assert.Equal([("Cost center", 2)], stats.Breakdowns[Key(DimensionKind.Attribute, "paid-via")].Select(v => (v.Label!, v.Bookings)));
        Assert.True(stats.Dimensions.Single(d => d.Key == Key(DimensionKind.Attribute, "terms")).IsCheckbox);
        Assert.Equal([("PLA", 1), (null, 1)], stats.Breakdowns[Key(DimensionKind.Field, material)].Select(v => (v.Value, v.Bookings)));
        Assert.Equal([("Physics", 2m), (null, 1m)], stats.Breakdowns[Key(DimensionKind.User, "department")].Select(v => (v.Value, v.Hours)));

        var physics = await GetAsync(new StatisticsQuery(Week, Week.AddDays(6), null,
            new Dictionary<string, IReadOnlyList<string?>> { [Key(DimensionKind.User, "department")] = ["physics"] }));
        Assert.Equal(new StatisticsMeasures(1, 2m, 0m), physics.Total with { Revenue = 0m });
    }

    [Fact]
    public async Task Export_lists_counted_bookings_with_payment_status_and_without_contact_data()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => (r.Price, r.PriceUnit) = (10m, PriceUnit.Hour));
        var paid = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        await BookAsync(Anna, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"), laser);
        Assert.True((await Bookings.SetPaidAsync(Admin, paid, true)).Succeeded);

        var export = (await _statistics.ExportAsync(Admin, new StatisticsQuery(Week, Week.AddDays(6)), En)).Value!;

        Assert.Equal([(PaymentStatus.Paid, 10m), (PaymentStatus.NotPaid, 20m)], export.Rows.Select(r => (r.PaymentStatus, r.Booking.Total)));
        Assert.Equal("Laser cutter", export.Rows[0].ResourceName);
        Assert.Equal(StatisticsProblem.InvalidPeriod,
            (await _statistics.ExportAsync(Admin, new StatisticsQuery(Week.AddDays(1), Week), En)).Problem);
    }
}
