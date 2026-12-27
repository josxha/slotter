using Slotter.Bookables;

namespace Slotter.Tests.Bookables;

public class ResourceRulesTests
{
    /// <summary>A valid resource that sets every setting itself; pass the id of an existing group when saving it.</summary>
    /// <summary>A valid resource that sets its settings itself; its group (loaded, standard defaults) only counts for unset settings.</summary>
    internal static Resource Valid(string name = "Laser cutter", int? groupId = 1) => new()
    {
        Name = name,
        GroupId = groupId,
        Group = groupId is { } id ? new ResourceGroup { Id = id, Name = "General", DefaultScheduleId = 1, Defaults = { BookableByAll = true } } : null,
        Price = 5m,
        Instances = 1,
        SlotMinutes = 30,
        DefaultScheduleId = 1,
        BookableByAll = true,
    };

    private static List<string> Codes(Resource r) => ResourceRules.NormalizeAndValidate(r).Select(i => i.Code).ToList();

    [Fact]
    public void Valid_resource_has_no_issues_and_is_normalized()
    {
        var r = Valid("  Laser cutter ");
        r.Description = "   ";
        Assert.Empty(Codes(r));
        Assert.Equal("Laser cutter", r.Name);
        Assert.Equal("LASER CUTTER", r.NormalizedName);
        Assert.Null(r.Description);
    }

    [Theory]
    [InlineData("", ResourceIssueCodes.NameRequired)]
    [InlineData("   ", ResourceIssueCodes.NameRequired)]
    public void Name_is_required(string name, string code) => Assert.Contains(code, Codes(Valid(name)));

    [Fact]
    public void Name_and_description_length_limited()
    {
        var r = Valid(new string('x', Resource.NameMaxLength + 1));
        r.Description = new string('y', Resource.DescriptionMaxLength + 1);
        Assert.Equal([ResourceIssueCodes.NameTooLong, ResourceIssueCodes.DescriptionTooLong], Codes(r));
        Assert.Empty(Codes(Valid(new string('x', Resource.NameMaxLength))));
    }

    [Theory]
    [InlineData("0", true)]
    [InlineData("1.5", true)]
    [InlineData("9999999.99", true)]
    [InlineData("-0.01", false)]
    [InlineData("1.005", false)]
    [InlineData("10000000", false)]
    public void Price_is_non_negative_with_two_decimals(string price, bool valid)
    {
        var r = Valid();
        r.Price = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(valid, !Codes(r).Contains(ResourceIssueCodes.PriceInvalid));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void Instances_from_1_to_100(int instances, bool valid)
    {
        var r = Valid();
        r.Instances = instances;
        Assert.Equal(valid, !Codes(r).Contains(ResourceIssueCodes.InstancesOutOfRange));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(15, true)]
    [InlineData(240, true)]
    [InlineData(480, true)]
    [InlineData(1440, true)]
    [InlineData(4, false)]
    [InlineData(25, false)]
    [InlineData(1000, false)]
    [InlineData(2880, false)]
    public void Slot_length_divides_the_day(int minutes, bool valid)
    {
        var r = Valid();
        r.SlotMinutes = minutes;
        var issues = ResourceRules.NormalizeAndValidate(r);
        Assert.Equal(valid, issues.All(i => i.Code != ResourceIssueCodes.SlotLengthInvalid));
        if (!valid)
        {
            Assert.Equal(ResourceFields.SlotMinutes, issues.Single().Field);
        }
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(30, true)]
    [InlineData(1440, true)]
    [InlineData(20, false)]
    [InlineData(-30, false)]
    [InlineData(1470, false)]
    public void Buffers_lie_on_the_slot_grid(int minutes, bool valid)
    {
        var before = Valid();
        before.BufferBeforeMinutes = minutes;
        var after = Valid();
        after.BufferAfterMinutes = minutes;

        Assert.Equal(valid, !ResourceRules.NormalizeAndValidate(before).Any(e => e.Field == ResourceFields.BufferBefore));
        Assert.Equal(valid, !ResourceRules.NormalizeAndValidate(after).Any(e => e.Field == ResourceFields.BufferAfter && e.Code == ResourceIssueCodes.BufferInvalid));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(60, true)]
    [InlineData(45, false)]
    [InlineData(0, false)]
    public void Minimum_duration_is_a_multiple_of_the_slot_length(int? minutes, bool valid)
    {
        var r = Valid();
        r.MinDurationMinutes = minutes;
        Assert.Equal(valid, !Codes(r).Contains(ResourceIssueCodes.MinDurationInvalid));
        Assert.Equal(minutes ?? 30, r.EffectiveMinDurationMinutes);
    }

    [Fact]
    public void Default_schedule_is_required()
    {
        var r = Valid();
        r.DefaultScheduleId = 0;
        Assert.Equal([ResourceIssueCodes.ScheduleRequired], Codes(r));
    }

    [Fact]
    public void Role_access_requires_a_role()
    {
        var r = Valid();
        r.BookableByAll = false;
        Assert.Equal([ResourceIssueCodes.AccessRoleRequired], Codes(r));

        r.OwnAccessRoles.Add(new ResourceRole { RoleId = "laser" });
        Assert.Empty(Codes(r));
    }

    [Fact]
    public void Access_roles_are_deduplicated_and_dropped_when_all_is_selected()
    {
        var r = Valid();
        r.OwnAccessRoles.Add(new ResourceRole { RoleId = "laser" });
        Assert.Empty(Codes(r));
        Assert.Empty(r.OwnAccessRoles);

        r.BookableByAll = false;
        r.OwnAccessRoles.Add(new ResourceRole { RoleId = "laser" });
        r.OwnAccessRoles.Add(new ResourceRole { RoleId = "laser" });
        Assert.Empty(Codes(r));
        Assert.Single(r.OwnAccessRoles);
    }

    [Fact]
    public void Role_schedule_needs_role_and_schedule_and_one_per_role()
    {
        var r = Valid();
        r.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = "staff", ScheduleId = 2 });
        r.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = "staff", ScheduleId = 3 });
        r.OwnRoleSchedules.Add(new ResourceRoleSchedule { RoleId = "", ScheduleId = 3 });
        var issues = ResourceRules.NormalizeAndValidate(r);
        Assert.Equal(
            [(ResourceIssueCodes.RoleScheduleDuplicate, ResourceFields.RoleSchedule(1)), (ResourceIssueCodes.RoleScheduleIncomplete, ResourceFields.RoleSchedule(2))],
            issues.Select(i => (i.Code, i.Field)));
    }

    [Fact]
    public void Option_assigned_once_and_selected()
    {
        var r = Valid();
        r.Options.Add(new ResourceOptionAssignment { OptionId = 1 });
        r.Options.Add(new ResourceOptionAssignment { OptionId = 1, Required = true });
        r.Options.Add(new ResourceOptionAssignment { OptionId = 0 });
        var issues = ResourceRules.NormalizeAndValidate(r);
        Assert.Equal(
            [(ResourceIssueCodes.OptionDuplicate, ResourceFields.Option(1)), (ResourceIssueCodes.OptionIncomplete, ResourceFields.Option(2))],
            issues.Select(i => (i.Code, i.Field)));
    }

    [Fact]
    public void Only_one_assigned_option_may_replace_the_price()
    {
        static ResourceOption Option(string name, PriceMode mode) =>
            new() { Name = name, Values = [new ResourceOptionValue { Name = "x", PriceMode = mode }] };

        Assert.Empty(ResourceRules.ReplacingOptionsConflict([Option("Material", PriceMode.Replaces), Option("Finish", PriceMode.Adds)]));
        Assert.Equal(["Material", "Service level"],
            ResourceRules.ReplacingOptionsConflict([Option("Material", PriceMode.Replaces), Option("Service level", PriceMode.Replaces)]));
    }

    [Fact]
    public void Price_per_hour_with_option_values()
    {
        var r = Valid();
        r.Price = 1m;
        var pla = new ResourceOptionValue { Name = "PLA", Price = 0.5m, PriceMode = PriceMode.Adds };
        var resin = new ResourceOptionValue { Name = "Resin", Price = 3m, PriceMode = PriceMode.Replaces };
        var support = new ResourceOptionValue { Name = "Support removal", Price = 0.2m, PriceMode = PriceMode.Adds };
        Assert.Equal(new PriceRates(1m, 0m), PriceCalculator.Rates(r, []));
        Assert.Equal(new PriceRates(1.5m, 0m), PriceCalculator.Rates(r, [pla]));
        Assert.Equal(new PriceRates(3.2m, 0m), PriceCalculator.Rates(r, [resin, support]));
    }

    [Fact]
    public void Discounts_reduce_the_price_per_hour_down_to_zero()
    {
        var r = Valid();
        r.Price = 1m;
        var member = new ResourceOptionValue { Name = "Member", Price = -0.3m, PriceMode = PriceMode.Adds };
        var free = new ResourceOptionValue { Name = "Free", Price = -2m, PriceMode = PriceMode.Adds };
        Assert.Equal(new PriceRates(0.7m, 0m), PriceCalculator.Rates(r, [member]));
        Assert.Equal(new PriceRates(0m, 0m), PriceCalculator.Rates(r, [free]));
    }

    [Fact]
    public void Prices_of_both_units_add_to_their_own_sum()
    {
        var r = Valid();
        (r.Price, r.PriceUnit) = (20m, PriceUnit.Day);
        var thread = new ResourceOptionValue { Name = "Thread", Price = 0.5m, PriceUnit = PriceUnit.Hour };
        var cover = new ResourceOptionValue { Name = "Cover", Price = 2m, PriceUnit = PriceUnit.Day };
        Assert.Equal(new PriceRates(0m, 20m), PriceCalculator.Rates(r, []));
        Assert.Equal(new PriceRates(0.5m, 22m), PriceCalculator.Rates(r, [thread, cover]));
    }

    [Fact]
    public void Replacing_value_brings_its_own_unit()
    {
        var r = Valid();
        (r.Price, r.PriceUnit) = (0.5m, PriceUnit.Hour);
        var lending = new ResourceOptionValue { Name = "Lending", Price = 5m, PriceUnit = PriceUnit.Day, PriceMode = PriceMode.Replaces };
        var thread = new ResourceOptionValue { Name = "Thread", Price = 0.3m, PriceUnit = PriceUnit.Hour };
        Assert.Equal(new PriceRates(0m, 5m), PriceCalculator.Rates(r, [lending]));
        Assert.Equal(new PriceRates(0.3m, 5m), PriceCalculator.Rates(r, [lending, thread]));
    }

    [Fact]
    public void Discount_only_reduces_its_unit()
    {
        var r = Valid();
        (r.Price, r.PriceUnit) = (20m, PriceUnit.Day);
        var member = new ResourceOptionValue { Name = "Member", Price = -1m, PriceUnit = PriceUnit.Hour };
        var dayDiscount = new ResourceOptionValue { Name = "Weekly", Price = -5m, PriceUnit = PriceUnit.Day };
        Assert.Equal(new PriceRates(0m, 20m), PriceCalculator.Rates(r, [member]));
        Assert.Equal(new PriceRates(0m, 15m), PriceCalculator.Rates(r, [member, dayDiscount]));
    }

    [Theory]
    [InlineData(5, PriceUnit.Hour, 5)]
    [InlineData(24, PriceUnit.Day, 1)]
    public void Hourly_equivalent_counts_a_day_as_24_hours(int price, PriceUnit unit, int expected) =>
        Assert.Equal(expected, PriceRates.HourlyEquivalent(price, unit));

    [Theory]
    [InlineData(-5)]
    [InlineData(525_601)]
    public void Cancellation_deadline_out_of_range(int minutes)
    {
        var r = Valid();
        r.CancellationDeadlineMinutes = minutes;
        var issue = Assert.Single(ResourceRules.NormalizeAndValidate(r));
        Assert.Equal((ResourceIssueCodes.CancellationDeadlineInvalid, ResourceFields.CancellationDeadline),
            (issue.Code, issue.Field));
        Assert.Equal(new object[] { TimeSpan.FromDays(365) }, issue.Args);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(525_601)]
    public void Booking_horizon_out_of_range(int minutes)
    {
        var r = Valid();
        r.BookingHorizonMinutes = minutes;
        var issue = Assert.Single(ResourceRules.NormalizeAndValidate(r));
        Assert.Equal((ResourceIssueCodes.BookingHorizonInvalid, ResourceFields.BookingHorizon), (issue.Code, issue.Field));
        Assert.Equal(new object[] { TimeSpan.FromDays(365) }, issue.Args);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(525_600)]
    public void Booking_horizon_may_be_empty_or_in_range(int? minutes)
    {
        var r = Valid();
        r.BookingHorizonMinutes = minutes;
        Assert.Empty(ResourceRules.NormalizeAndValidate(r));
    }

    [Fact]
    public void Cancellation_deadline_defaults_to_one_day_and_may_be_empty()
    {
        var r = Valid();
        Assert.Equal(1440, r.CancellationDeadlineMinutes);
        r.CancellationDeadlineMinutes = null;
        Assert.Empty(ResourceRules.NormalizeAndValidate(r));
    }

    [Fact]
    public void New_options_are_trimmed_and_checked_with_the_option_rules_at_their_row()
    {
        var r = Valid();
        r.NewOptions =
        [
            new NewResourceOption { Name = " Material ", Values = [" Wood "] },
            new NewResourceOption { Name = "Colour" },
            new NewResourceOption { Name = "material", Values = ["PLA"] },
            new NewResourceOption { Name = "", Values = ["A", "a"] },
        ];
        var issues = ResourceRules.NormalizeAndValidate(r);
        Assert.Equal("Material", r.NewOptions[0].Name);
        Assert.Equal(["Wood"], r.NewOptions[0].Values);
        Assert.Equal(
            [
                (ResourceIssueCodes.ValuesMissing, ResourceFields.NewOption(1)),
                (ResourceIssueCodes.NameDuplicate, ResourceFields.NewOption(2)),
                (ResourceIssueCodes.NameRequired, ResourceFields.NewOption(3)),
                (ResourceIssueCodes.ValueNameDuplicate, ResourceFields.NewOption(3)),
            ],
            issues.Select(i => (i.Code, i.Field)));
    }

    [Fact]
    public void New_option_gets_default_values_usable_by_all()
    {
        var option = new NewResourceOption { Name = "Material", Values = ["Wood"] }.ToOption();
        Assert.Equal("MATERIAL", option.NormalizedName);
        var value = Assert.Single(option.Values);
        Assert.Equal(("Wood", "WOOD", 0m, PriceMode.Adds, true),
            (value.Name, value.NormalizedName, value.Price, value.PriceMode, value.UsableByAll));
    }
}

