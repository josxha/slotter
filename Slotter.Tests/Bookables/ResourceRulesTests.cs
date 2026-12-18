using Slotter.Bookables;

namespace Slotter.Tests.Bookables;

public class ResourceRulesTests
{
    internal static Resource Valid(string name = "Laser cutter") => new()
    {
        Name = name,
        PricePerHour = 5m,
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
        r.PricePerHour = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);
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

        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.Access });
        Assert.Empty(Codes(r));
    }

    [Fact]
    public void Access_roles_are_deduplicated_and_dropped_when_all_is_selected()
    {
        var r = Valid();
        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.Access });
        Assert.Empty(Codes(r));
        Assert.Empty(r.Roles);

        r.BookableByAll = false;
        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.Access });
        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.Access });
        Assert.Empty(Codes(r));
        Assert.Single(r.Roles);
    }

    [Fact]
    public void Role_schedule_needs_role_and_schedule_and_one_per_role()
    {
        var r = Valid();
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = "staff", ScheduleId = 2 });
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = "staff", ScheduleId = 3 });
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = "", ScheduleId = 3 });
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
        r.PricePerHour = 1m;
        var pla = new ResourceOptionValue { Name = "PLA", PricePerHour = 0.5m, PriceMode = PriceMode.Adds };
        var resin = new ResourceOptionValue { Name = "Resin", PricePerHour = 3m, PriceMode = PriceMode.Replaces };
        var support = new ResourceOptionValue { Name = "Support removal", PricePerHour = 0.2m, PriceMode = PriceMode.Adds };
        Assert.Equal(1m, PriceCalculator.PerHour(r, []));
        Assert.Equal(1.5m, PriceCalculator.PerHour(r, [pla]));
        Assert.Equal(3.2m, PriceCalculator.PerHour(r, [resin, support]));
    }

    [Fact]
    public void Discounts_reduce_the_price_per_hour_down_to_zero()
    {
        var r = Valid();
        r.PricePerHour = 1m;
        var member = new ResourceOptionValue { Name = "Member", PricePerHour = -0.3m, PriceMode = PriceMode.Adds };
        var free = new ResourceOptionValue { Name = "Free", PricePerHour = -2m, PriceMode = PriceMode.Adds };
        Assert.Equal(0.7m, PriceCalculator.PerHour(r, [member]));
        Assert.Equal(0m, PriceCalculator.PerHour(r, [free]));
    }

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
            (value.Name, value.NormalizedName, value.PricePerHour, value.PriceMode, value.UsableByAll));
    }
}

