namespace Slotter.Components;

/// <summary>Search of the sortable lists: case-insensitive substring match on the shown texts of a row.</summary>
public static class ListSearch
{
    /// <summary>True if <paramref name="term"/> is empty or contained in one of <paramref name="values"/>, ignoring case.</summary>
    public static bool Matches(string? term, params string?[] values)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return true;
        }

        var t = term.Trim();
        return values.Any(v => v?.Contains(t, StringComparison.CurrentCultureIgnoreCase) == true);
    }
}
