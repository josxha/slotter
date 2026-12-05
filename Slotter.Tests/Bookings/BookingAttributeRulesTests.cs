using System.Globalization;
using Slotter.Bookings;

namespace Slotter.Tests.Bookings;

public class BookingAttributeRulesTests
{
    public static List<BookingAttributeDefinition> Definitions() =>
    [
        new()
        {
            Key = "terms", Label = "I accept the terms of use", Labels = new() { ["de"] = "Ich akzeptiere die Nutzungsbedingungen" },
            Type = BookingAttributeType.Checkbox, Required = true, Url = "https://example.org/lab-rules",
        },
        new()
        {
            Key = "paid-via", Label = "Paid via", Labels = new() { ["de"] = "Bezahlt über" }, Type = BookingAttributeType.Select, Required = true,
            Choices =
            [
                new() { Value = "print-account", Label = "Print account", Labels = new() { ["de"] = "Druckkonto" } },
                new() { Value = "cost-center", Label = "Cost center", Labels = new() { ["de"] = "Kostenstelle" } },
            ],
        },
        new() { Key = "project", Label = "Project", MaxLength = 10 },
    ];

    private static List<(BookingProblemCode, string)> Check(Dictionary<string, string?> values) =>
        BookingAttributeRules.Check(Definitions(), values).Select(p => (p.Code, p.Field)).ToList();

    [Fact]
    public void Required_checkbox_not_checked()
    {
        Assert.Equal([(BookingProblemCode.AttributeRequired, "Attribute:terms")],
            Check(new() { ["terms"] = "false", ["paid-via"] = "cost-center" }));
    }

    [Fact]
    public void Required_select()
    {
        Assert.Equal([(BookingProblemCode.AttributeRequired, "Attribute:paid-via")], Check(new() { ["terms"] = "true" }));
        Assert.Empty(Check(new() { ["terms"] = "true", ["paid-via"] = "cost-center" }));
    }

    [Fact]
    public void Value_not_a_choice()
    {
        Assert.Equal([(BookingProblemCode.AttributeInvalid, "Attribute:paid-via")], Check(new() { ["terms"] = "true", ["paid-via"] = "cash" }));
    }

    [Fact]
    public void Text_too_long()
    {
        Assert.Equal([(BookingProblemCode.AttributeTooLong, "Attribute:project")],
            Check(new() { ["terms"] = "true", ["paid-via"] = "cost-center", ["project"] = "12345678901" }));
    }

    [Fact]
    public void Resolve_stores_labels_per_culture()
    {
        var values = BookingAttributeRules.Resolve(Definitions(),
            new Dictionary<string, string?> { ["terms"] = "true", ["paid-via"] = "cost-center", ["project"] = "  " }, new CultureInfo("de"));
        Assert.Equal(
            [("terms", "Ich akzeptiere die Nutzungsbedingungen", "true", null), ("paid-via", "Bezahlt über", "cost-center", "Kostenstelle")],
            values.Select(v => (v.Key, v.Label, v.Value, v.ValueLabel)));
    }

    [Fact]
    public void Unchecked_optional_checkbox_is_stored_as_false()
    {
        var definitions = new List<BookingAttributeDefinition> { new() { Key = "newsletter", Label = "Newsletter", Type = BookingAttributeType.Checkbox } };
        var value = BookingAttributeRules.Resolve(definitions, new Dictionary<string, string?>(), CultureInfo.InvariantCulture).Single();
        Assert.Equal("false", value.Value);
    }
}
