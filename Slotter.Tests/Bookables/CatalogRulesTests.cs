using System.Globalization;
using Slotter.Bookables;

namespace Slotter.Tests.Bookables;

public class CatalogRulesTests
{
    [Fact]
    public void Group_is_normalized_and_validated()
    {
        var g = new ResourceGroup { Name = "  3D printing ", Description = " ", DefaultScheduleId = 1 };
        Assert.Empty(ResourceGroupRules.NormalizeAndValidate(g));
        Assert.Equal("3D printing", g.Name);
        Assert.Equal("3D PRINTING", g.NormalizedName);
        Assert.Null(g.Description);

        var bad = new ResourceGroup { Name = new string('x', ResourceGroup.NameMaxLength + 1), Description = new string('y', ResourceGroup.DescriptionMaxLength + 1), DefaultScheduleId = 1 };
        Assert.Equal([ResourceIssueCodes.NameTooLong, ResourceIssueCodes.DescriptionTooLong],
            ResourceGroupRules.NormalizeAndValidate(bad).Select(i => i.Code));
        Assert.Equal([ResourceIssueCodes.NameRequired], ResourceGroupRules.NormalizeAndValidate(new ResourceGroup { Name = " ", DefaultScheduleId = 1 }).Select(i => i.Code));
    }

    private static ResourceOption Material(params ResourceOptionValue[] values) => new() { Name = " Material ", Values = values.ToList() };

    [Fact]
    public void Display_name_is_trimmed_optional_and_limited()
    {
        var blank = Material(new ResourceOptionValue { Name = "PLA" });
        blank.DisplayName = " ";
        Assert.Empty(ResourceOptionRules.NormalizeAndValidate(blank));
        Assert.Null(blank.DisplayName);
        Assert.Equal("Material", blank.ShownName);

        var shown = Material(new ResourceOptionValue { Name = "PLA" });
        shown.DisplayName = " Filament ";
        Assert.Empty(ResourceOptionRules.NormalizeAndValidate(shown));
        Assert.Equal(("Material", "Filament"), (shown.Name, shown.ShownName));

        var tooLong = Material(new ResourceOptionValue { Name = "PLA" });
        tooLong.DisplayName = new string('x', ResourceOption.NameMaxLength + 1);
        Assert.Equal([(ResourceIssueCodes.NameTooLong, ResourceFields.DisplayName)],
            ResourceOptionRules.NormalizeAndValidate(tooLong).Select(i => (i.Code, i.Field)));
    }

    [Fact]
    public void Shown_names_conflict_in_any_language()
    {
        var pla = new ResourceOption { Name = "Material (PLA)", DisplayName = "Material" };
        var resin = new ResourceOption { Name = "Material (resin)", DisplayName = "Resin" };
        Assert.Null(ResourceRules.ShownNameConflict([pla, resin]));

        Assert.Equal(new ShownNameClash("Material", "en"), ResourceRules.ShownNameConflict([pla, new ResourceOption { Name = " material " }]));

        pla.Translations["de"] = new Slotter.Localization.ContentTranslation("Werkstoff");
        resin.Translations["de"] = new Slotter.Localization.ContentTranslation("werkstoff");
        var clash = ResourceRules.ShownNameConflict([pla, resin]);
        Assert.Equal(("Werkstoff", "de", "Deutsch"), (clash!.Name, clash.Culture, clash.Language));
    }

    [Fact]
    public void Valid_option_is_normalized()
    {
        var o = Material(new ResourceOptionValue { Name = " PLA ", Price = 0.5m }, new ResourceOptionValue { Name = "rPLA" });
        Assert.Empty(ResourceOptionRules.NormalizeAndValidate(o));
        Assert.Equal("Material", o.Name);
        Assert.Equal("MATERIAL", o.NormalizedName);
        Assert.Equal("PLA", o.Values[0].Name);
        Assert.Equal("PLA", o.Values[0].NormalizedName);
    }

    [Fact]
    public void Option_needs_a_value()
    {
        Assert.Equal([(ResourceIssueCodes.ValuesMissing, ResourceFields.Values)],
            ResourceOptionRules.NormalizeAndValidate(Material()).Select(i => (i.Code, i.Field)));
    }

    [Theory]
    [InlineData("-0.5", PriceMode.Adds, true)]
    [InlineData("-9999999.99", PriceMode.Adds, true)]
    [InlineData("-10000000", PriceMode.Adds, false)]
    [InlineData("-0.005", PriceMode.Adds, false)]
    [InlineData("-0.5", PriceMode.Replaces, false)]
    [InlineData("0", PriceMode.Replaces, true)]
    public void Adding_values_may_be_discounts(string price, PriceMode mode, bool valid)
    {
        var o = Material(new ResourceOptionValue
        {
            Name = "Member", Price = decimal.Parse(price, CultureInfo.InvariantCulture), PriceMode = mode,
        });
        Assert.Equal(valid, !ResourceOptionRules.NormalizeAndValidate(o).Any(i => i.Code == ResourceIssueCodes.ValuePriceInvalid));
    }

    [Fact]
    public void Values_need_unique_names_and_valid_prices()
    {
        var o = Material(
            new ResourceOptionValue { Name = "PLA" },
            new ResourceOptionValue { Name = " pla " },
            new ResourceOptionValue { Name = "", Price = -1m, PriceMode = PriceMode.Replaces },
            new ResourceOptionValue { Name = new string('x', ResourceOptionValue.NameMaxLength + 1), Price = 0.001m });
        Assert.Equal(
            [
                (ResourceIssueCodes.ValueNameDuplicate, ResourceFields.Value(1)),
                (ResourceIssueCodes.ValueNameRequired, ResourceFields.Value(2)),
                (ResourceIssueCodes.ValuePriceInvalid, ResourceFields.Value(2)),
                (ResourceIssueCodes.ValueNameTooLong, ResourceFields.Value(3)),
                (ResourceIssueCodes.ValuePriceInvalid, ResourceFields.Value(3)),
            ],
            ResourceOptionRules.NormalizeAndValidate(o).Select(i => (i.Code, i.Field)));
    }

    [Fact]
    public void Restricted_value_needs_a_role_and_unrestricted_value_drops_roles()
    {
        var restricted = new ResourceOptionValue { Name = "Resin", UsableByAll = false };
        var open = new ResourceOptionValue { Name = "PLA", Roles = [new ResourceOptionValueRole { RoleId = "x" }] };
        var o = Material(restricted, open);
        Assert.Equal([(ResourceIssueCodes.ValueRoleRequired, ResourceFields.Value(0))],
            ResourceOptionRules.NormalizeAndValidate(o).Select(i => (i.Code, i.Field)));
        Assert.Empty(o.Values[1].Roles);

        restricted.Roles = [new() { RoleId = "resin" }, new() { RoleId = "resin" }];
        Assert.Empty(ResourceOptionRules.NormalizeAndValidate(o));
        Assert.Single(o.Values[0].Roles);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(1440, null, true)]
    [InlineData(1440, 2880, true)]
    [InlineData(25, null, false)]
    [InlineData(2880, null, false)]
    [InlineData(1440, 2160, false)]
    [InlineData(null, 90, true)]
    [InlineData(null, 0, false)]
    public void Value_booking_rules(int? slot, int? min, bool valid)
    {
        var o = Material(new ResourceOptionValue { Name = "Lending", SlotMinutes = slot, MinDurationMinutes = min, EndRule = EndRule.EndInLaterOpening });
        var issues = ResourceOptionRules.NormalizeAndValidate(o);
        Assert.Equal(valid, issues.Count == 0);
        Assert.All(issues, i => Assert.StartsWith(ResourceFields.Value(0) + ".", i.Field));
    }

    [Fact]
    public void Value_issues_name_the_field()
    {
        var o = Material(new ResourceOptionValue { Name = "A", SlotMinutes = 25 }, new ResourceOptionValue { Name = "B", SlotMinutes = 1440, MinDurationMinutes = 2160 });
        Assert.Equal([(ResourceIssueCodes.SlotLengthInvalid, ResourceFields.ValueSlot(0)), (ResourceIssueCodes.MinDurationInvalid, ResourceFields.ValueMinDuration(1))],
            ResourceOptionRules.NormalizeAndValidate(o).Select(i => (i.Code, i.Field)));
    }

    [Fact]
    public void Values_off_the_resource_grid()
    {
        var o = Material(
            new ResourceOptionValue { Name = "Day", SlotMinutes = 1440 },
            new ResourceOptionValue { Name = "Ninety", SlotMinutes = 90 },
            new ResourceOptionValue { Name = "Long", MinDurationMinutes = 90 },
            new ResourceOptionValue { Name = "Plain" });
        Assert.Equal(["Ninety", "Long"], ResourceRules.ValuesOffGrid(o, 60));
        Assert.Empty(ResourceRules.ValuesOffGrid(o, 30));
    }

    [Fact]
    public void Only_one_option_with_booking_rules()
    {
        var a = new ResourceOption { Name = "Booking type", Values = [new ResourceOptionValue { Name = "Lending", SlotMinutes = 1440 }] };
        var b = new ResourceOption { Name = "Service", Values = [new ResourceOptionValue { Name = "Late", EndRule = EndRule.EndMayExceed }] };
        var c = new ResourceOption { Name = "Material", Values = [new ResourceOptionValue { Name = "PLA" }] };
        Assert.Empty(ResourceRules.BookingRuleOptionsConflict([a, c]));
        Assert.Equal(["Booking type", "Service"], ResourceRules.BookingRuleOptionsConflict([a, b, c]));
    }
}
