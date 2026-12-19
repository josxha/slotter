using Slotter.Bookables;

namespace Slotter.Components.Pages.Bookables;

/// <summary>
/// The "New option" rows of the resource form, backed by <see cref="Resource.NewOptions"/>, with the text each row's value input
/// holds before it becomes a value.
/// </summary>
public sealed class NewOptionRows(List<NewResourceOption> rows)
{
    private readonly Dictionary<NewResourceOption, string> _pending = new(ReferenceEqualityComparer.Instance);

    public IReadOnlyList<NewResourceOption> Rows => rows;

    public void Add() => rows.Add(new NewResourceOption());

    public void Remove(int index)
    {
        _pending.Remove(rows[index]);
        rows.RemoveAt(index);
    }

    public string Pending(NewResourceOption row) => _pending.GetValueOrDefault(row, "");

    public void SetPending(NewResourceOption row, string? text) => _pending[row] = text ?? "";

    /// <summary>Adds the typed text as a value and clears the input; empty text and values already added are ignored.</summary>
    public void Commit(NewResourceOption row)
    {
        var value = Pending(row).Trim();
        _pending[row] = "";
        if (value.Length > 0 && !row.Values.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            row.Values.Add(value);
        }
    }

    /// <summary>Commits the typed text of every row, so a value without Enter is not lost on save.</summary>
    public void CommitAll()
    {
        foreach (var row in rows)
        {
            Commit(row);
        }
    }
}
