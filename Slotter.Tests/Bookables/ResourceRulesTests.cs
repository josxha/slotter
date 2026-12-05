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
        SelfBookingEveryone = true,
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
    [InlineData(4, false)]
    [InlineData(25, false)]
    [InlineData(480, false)]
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
    public void Roles_are_dropped_when_all_or_everyone_is_selected()
    {
        var r = Valid();
        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.Access });
        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.Access });
        r.Roles.Add(new ResourceRole { RoleId = "staff", Kind = ResourceRoleKind.SelfBooking });
        Assert.Empty(Codes(r));
        Assert.Empty(r.Roles);

        r.SelfBookingEveryone = false;
        r.Roles.Add(new ResourceRole { RoleId = "staff", Kind = ResourceRoleKind.SelfBooking });
        r.Roles.Add(new ResourceRole { RoleId = "staff", Kind = ResourceRoleKind.SelfBooking });
        Assert.Empty(Codes(r));
        Assert.Single(r.Roles);
    }

    [Fact]
    public void Self_booking_roles_without_access_are_reported()
    {
        var r = Valid();
        r.BookableByAll = false;
        r.SelfBookingEveryone = false;
        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.Access });
        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.SelfBooking });
        r.Roles.Add(new ResourceRole { RoleId = "team", Kind = ResourceRoleKind.SelfBooking });
        Assert.Equal(["team"], ResourceRules.SelfBookingRolesWithoutAccess(r));
        r.BookableByAll = true;
        Assert.Empty(ResourceRules.SelfBookingRolesWithoutAccess(r));
    }

    [Fact]
    public void Self_booking_without_roles_is_valid()
    {
        var r = Valid();
        r.SelfBookingEveryone = false;
        Assert.Empty(Codes(r));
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
    public void Materials_need_unique_names_and_valid_prices()
    {
        var r = Valid();
        r.Materials.Add(new ResourceMaterial { Name = "Acrylic", PricePerHour = 2m });
        r.Materials.Add(new ResourceMaterial { Name = " acrylic ", PricePerHour = 2m });
        r.Materials.Add(new ResourceMaterial { Name = "", PricePerHour = -1m });
        var issues = ResourceRules.NormalizeAndValidate(r);
        Assert.Equal(
            [
                (ResourceIssueCodes.MaterialNameDuplicate, ResourceFields.Material(1)),
                (ResourceIssueCodes.MaterialNameRequired, ResourceFields.Material(2)),
                (ResourceIssueCodes.MaterialPriceInvalid, ResourceFields.Material(2)),
            ],
            issues.Select(i => (i.Code, i.Field)));
        Assert.Equal("acrylic", r.Materials[1].Name);
    }

    [Fact]
    public void Material_required_needs_a_material()
    {
        var r = Valid();
        r.MaterialRequired = true;
        Assert.Equal([ResourceIssueCodes.MaterialMissing], Codes(r));
        r.Materials.Add(new ResourceMaterial { Name = "PLA" });
        Assert.Empty(Codes(r));
    }

    [Fact]
    public void Price_per_hour_with_material()
    {
        var r = Valid();
        r.PricePerHour = 5m;
        var adds = new ResourceMaterial { Name = "Acrylic", PricePerHour = 2m, PriceMode = MaterialPriceMode.Adds };
        var replaces = new ResourceMaterial { Name = "Own material", PricePerHour = 3m, PriceMode = MaterialPriceMode.Replaces };
        Assert.Equal(5m, PriceCalculator.PerHour(r, null));
        Assert.Equal(7m, PriceCalculator.PerHour(r, adds));
        Assert.Equal(3m, PriceCalculator.PerHour(r, replaces));
    }
}
