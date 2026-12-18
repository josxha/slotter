namespace Slotter.Components.Shared;

/// <summary>
/// Search for autocomplete fields that hold a selected value. Opening the list of such a field searches for the field text, which is the
/// display text of the selected value and matches no entry, so the list would stay closed. The selected value is listed instead.
/// Pass the field's <c>ToStringFunc</c> as <paramref name="display"/>, so both stay the same.
/// </summary>
public static class SelectedFirstSearch
{
    public static async Task<IEnumerable<T>> SearchAsync<T>(T? selected, string? term, Func<T, string?> display,
        Func<string?, CancellationToken, Task<List<T>>> search, CancellationToken ct) where T : class =>
        selected is not null && string.Equals(term?.Trim(), display(selected)?.Trim(), StringComparison.Ordinal)
            ? [selected]
            : await search(term, ct);
}
