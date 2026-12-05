using Slotter.Bookings;

namespace Slotter.Tests.Bookings;

public sealed class LineDiffTests
{
    private static List<(DiffKind, string)> Diff(string[] before, string[] after) =>
        LineDiff.Compute(before, after).Select(l => (l.Kind, l.Text)).ToList();

    [Fact]
    public void Unchanged_lines_stay_plain() =>
        Assert.Equal([(DiffKind.Unchanged, "a"), (DiffKind.Unchanged, "b")], Diff(["a", "b"], ["a", "b"]));

    [Fact]
    public void Replaced_line_is_removed_then_added() =>
        Assert.Equal([(DiffKind.Removed, "PLA"), (DiffKind.Added, "PETG"), (DiffKind.Unchanged, "Room 2")],
            Diff(["PLA", "Room 2"], ["PETG", "Room 2"]));

    [Fact]
    public void Added_and_removed_lines() =>
        Assert.Equal([(DiffKind.Removed, "a"), (DiffKind.Unchanged, "b"), (DiffKind.Added, "c")], Diff(["a", "b"], ["b", "c"]));

    [Fact]
    public void Empty_before_adds_everything() =>
        Assert.Equal([(DiffKind.Added, "x"), (DiffKind.Added, "y")], Diff([], ["x", "y"]));
}
