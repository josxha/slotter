namespace Slotter.Bookings;

public enum DiffKind
{
    Unchanged,
    Removed,
    Added,
}

public sealed record DiffLine(DiffKind Kind, string Text);

/// <summary>Line diff by longest common subsequence: removed lines before added lines at each change.</summary>
public static class LineDiff
{
    public static List<DiffLine> Compute(IReadOnlyList<string> before, IReadOnlyList<string> after)
    {
        var lcs = new int[before.Count + 1, after.Count + 1];
        for (var i = before.Count - 1; i >= 0; i--)
        {
            for (var j = after.Count - 1; j >= 0; j--)
            {
                lcs[i, j] = before[i] == after[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            }
        }

        var result = new List<DiffLine>();
        int x = 0, y = 0;
        while (x < before.Count || y < after.Count)
        {
            if (x < before.Count && y < after.Count && before[x] == after[y])
            {
                result.Add(new(DiffKind.Unchanged, before[x++]));
                y++;
            }
            else if (y == after.Count || (x < before.Count && lcs[x + 1, y] >= lcs[x, y + 1]))
            {
                result.Add(new(DiffKind.Removed, before[x++]));
            }
            else
            {
                result.Add(new(DiffKind.Added, after[y++]));
            }
        }

        return result;
    }
}
