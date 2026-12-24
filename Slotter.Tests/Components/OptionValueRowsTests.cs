using Slotter.Bookables;
using Slotter.Components.Pages.Bookables;

namespace Slotter.Tests.Components;

public class OptionValueRowsTests
{
    private static OptionValueRows Rows(params string[] names) => new(names.Select(n => new ResourceOptionValue { Name = n }));

    private static string[] Names(OptionValueRows rows) => rows.Rows.Select(r => r.Value.Name).ToArray();

    [Fact]
    public void Overrides_start_from_the_stored_value()
    {
        var plain = new OptionValueRow(new ResourceOptionValue { Name = "PLA" });
        Assert.False(plain.OverridesPrice || plain.RestrictedToRoles || plain.OverridesSlot || plain.OverridesMinDuration || plain.OverridesEndRule);

        var replacing = new OptionValueRow(new ResourceOptionValue { PriceMode = PriceMode.Replaces });
        Assert.True(replacing.OverridesPrice);

        var full = new OptionValueRow(new ResourceOptionValue
        {
            Price = -1m, UsableByAll = false, Roles = [new() { RoleId = "r" }], SlotMinutes = 60, MinDurationMinutes = 120, EndRule = EndRule.EndMayExceed,
        });
        Assert.True(full.OverridesPrice && full.RestrictedToRoles && full.OverridesSlot && full.OverridesMinDuration && full.OverridesEndRule);
        Assert.Equal(["r"], full.RoleIds);
    }

    [Fact]
    public void Switched_off_attributes_are_saved_as_defaults_and_kept_in_the_row()
    {
        var row = new OptionValueRow(new ResourceOptionValue
        {
            Id = 3, Name = "Lending", Price = 5m, PriceUnit = PriceUnit.Day, PriceMode = PriceMode.Replaces, UsableByAll = false,
            Roles = [new() { RoleId = "r" }], SlotMinutes = 1440, MinDurationMinutes = 2880, EndRule = EndRule.EndInLaterOpening,
        })
        {
            OverridesPrice = false, RestrictedToRoles = false, OverridesSlot = false, OverridesMinDuration = false, OverridesEndRule = false,
        };

        var saved = row.ToValue();

        Assert.Equal((3, "Lending", 0m, PriceUnit.Hour, PriceMode.Adds, true), (saved.Id, saved.Name, saved.Price, saved.PriceUnit, saved.PriceMode, saved.UsableByAll));
        Assert.Empty(saved.Roles);
        Assert.Equal(((int?)null, (int?)null, (EndRule?)null), (saved.SlotMinutes, saved.MinDurationMinutes, saved.EndRule));
        Assert.Equal((5m, 1440, EndRule.EndInLaterOpening), (row.Value.Price, row.Value.SlotMinutes, row.Value.EndRule));
    }

    [Fact]
    public void Turning_on_the_end_rule_starts_with_the_first_rule()
    {
        var row = new OptionValueRow(new ResourceOptionValue()) { OverridesEndRule = true };

        Assert.Equal(EndRule.WithinOpeningHours, row.ToValue().EndRule);
    }

    [Fact]
    public void First_row_is_open_and_toggling_opens_one_row_at_a_time()
    {
        var rows = Rows("PLA", "Resin");
        Assert.True(rows.IsOpen(rows.Rows[0]));

        rows.Toggle(rows.Rows[1]);
        Assert.Same(rows.Rows[1], rows.Open);
        rows.Toggle(rows.Rows[1]);
        Assert.Null(rows.Open);
        rows.OpenAt(0);
        Assert.Same(rows.Rows[0], rows.Open);
        Assert.Null(Rows().Open);
    }

    [Fact]
    public void Add_and_duplicate_open_the_new_row()
    {
        var rows = Rows("PLA", "Resin");
        rows.Rows[0].OverridesPrice = true;
        rows.Rows[0].Value.Price = 2m;

        rows.Duplicate(0, "PLA (copy)");
        Assert.Equal(["PLA", "PLA (copy)", "Resin"], Names(rows));
        Assert.Same(rows.Rows[1], rows.Open);
        Assert.Equal((2m, 0), (rows.Rows[1].ToValue().Price, rows.Rows[1].Value.Id));
        Assert.NotSame(rows.Rows[0].Value, rows.Rows[1].Value);

        rows.Add();
        Assert.Equal("", rows.Rows[^1].Value.Name);
        Assert.Same(rows.Rows[^1], rows.Open);
    }

    [Fact]
    public void Move_and_remove_keep_the_open_row()
    {
        var rows = Rows("PLA", "PETG", "Resin");
        var pla = rows.Rows[0];

        rows.Move(0, 2);
        Assert.Equal(["PETG", "Resin", "PLA"], Names(rows));
        rows.Move(0, -1);
        rows.Move(0, 3);
        rows.Move(1, 1);
        Assert.Equal(["PETG", "Resin", "PLA"], Names(rows));
        rows.Move(pla, 0);
        Assert.Equal(["PLA", "PETG", "Resin"], Names(rows));
        Assert.Same(pla, rows.Open);

        rows.Remove(2);
        Assert.Same(pla, rows.Open);
        rows.Remove(0);
        Assert.Null(rows.Open);
        Assert.Equal(["PETG"], rows.ToValues().Select(v => v.Name));
    }
}
