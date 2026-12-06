namespace Slotter.Components;

/// <summary>Name of a copy: the localized pattern (e.g. "{0} (copy)") applied to the original name, shortened to fit.</summary>
public static class CopyName
{
    /// <summary>
    /// <paramref name="pattern"/> with <paramref name="name"/>; if longer than <paramref name="maxLength"/>, the original name is
    /// cut so the suffix stays. A name already taken is reported by the save validation.
    /// </summary>
    public static string Of(string name, string pattern, int maxLength)
    {
        var full = string.Format(pattern, name);
        var excess = full.Length - maxLength;
        return excess <= 0 || excess >= name.Length ? full : string.Format(pattern, name[..^excess].TrimEnd());
    }
}
