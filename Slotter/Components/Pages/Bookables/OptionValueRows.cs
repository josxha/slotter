using Slotter.Bookables;

namespace Slotter.Components.Pages.Bookables;

/// <summary>
/// One value in the option form with the attributes it overrides. Inputs of an attribute that is switched off keep their content
/// while the form is open; <see cref="ToValue"/> writes the default for it.
/// </summary>
public sealed class OptionValueRow
{
    public OptionValueRow(ResourceOptionValue value)
    {
        Value = value;
        RoleIds = value.Roles.Select(r => r.RoleId).ToList();
        OverridesPrice = value.Price != 0 || value.PriceMode == PriceMode.Replaces;
        RestrictedToRoles = !value.UsableByAll;
        OverridesSlot = value.SlotMinutes is not null;
        OverridesMinDuration = value.MinDurationMinutes is not null;
        OverridesEndRule = value.EndRule is not null;
    }

    /// <summary>The entered data, including inputs of attributes that are switched off.</summary>
    public ResourceOptionValue Value { get; }

    /// <summary>Selected roles; the select needs its own collection per row.</summary>
    public IReadOnlyCollection<string> RoleIds { get; set; }

    public bool OverridesPrice { get; set; }

    public bool RestrictedToRoles { get; set; }

    public bool OverridesSlot { get; set; }

    public bool OverridesMinDuration { get; set; }

    private bool _overridesEndRule;

    /// <summary>Switching on without an entered end rule starts with the first rule.</summary>
    public bool OverridesEndRule
    {
        get => _overridesEndRule;
        set
        {
            _overridesEndRule = value;
            if (value)
            {
                Value.EndRule ??= default(EndRule);
            }
        }
    }

    /// <summary>
    /// Copy for "duplicate": same data and overrides, name <paramref name="name"/>, translated names renamed by
    /// <paramref name="renameTranslation"/>, not saved yet.
    /// </summary>
    public OptionValueRow Duplicate(string name, Func<string, string>? renameTranslation = null) => new(new ResourceOptionValue
    {
        Name = name,
        Translations = Localization.Localized.CopyRenamed(Value.Translations, renameTranslation ?? (n => n)),
        Price = Value.Price,
        PriceUnit = Value.PriceUnit,
        PriceMode = Value.PriceMode,
        UsableByAll = Value.UsableByAll,
        Roles = RoleIds.Select(id => new ResourceOptionValueRole { RoleId = id }).ToList(),
        SlotMinutes = Value.SlotMinutes,
        MinDurationMinutes = Value.MinDurationMinutes,
        EndRule = Value.EndRule,
    })
    {
        OverridesPrice = OverridesPrice,
        RestrictedToRoles = RestrictedToRoles,
        OverridesSlot = OverridesSlot,
        OverridesMinDuration = OverridesMinDuration,
        OverridesEndRule = OverridesEndRule,
    };

    /// <summary>The value to save: entered data for overridden attributes, the defaults of resource-options for the others.</summary>
    public ResourceOptionValue ToValue() => new()
    {
        Id = Value.Id,
        OptionId = Value.OptionId,
        Name = Value.Name,
        Translations = Value.Translations,
        Price = OverridesPrice ? Value.Price : 0,
        PriceUnit = OverridesPrice ? Value.PriceUnit : PriceUnit.Hour,
        PriceMode = OverridesPrice ? Value.PriceMode : PriceMode.Adds,
        UsableByAll = !RestrictedToRoles,
        Roles = RestrictedToRoles ? RoleIds.Select(id => new ResourceOptionValueRole { RoleId = id }).ToList() : [],
        SlotMinutes = OverridesSlot ? Value.SlotMinutes : null,
        MinDurationMinutes = OverridesMinDuration ? Value.MinDurationMinutes : null,
        EndRule = OverridesEndRule ? Value.EndRule : null,
    };
}

/// <summary>The values of the option form in their order, with the one value whose inputs are shown.</summary>
public sealed class OptionValueRows
{
    private readonly List<OptionValueRow> _rows;

    /// <summary>Rows for <paramref name="values"/>; the first one is open.</summary>
    public OptionValueRows(IEnumerable<ResourceOptionValue> values)
    {
        _rows = values.Select(v => new OptionValueRow(v)).ToList();
        Open = _rows.FirstOrDefault();
    }

    public IReadOnlyList<OptionValueRow> Rows => _rows;

    /// <summary>The row whose inputs are shown, or null.</summary>
    public OptionValueRow? Open { get; private set; }

    public bool IsOpen(OptionValueRow row) => ReferenceEquals(Open, row);

    public int IndexOf(OptionValueRow row) => _rows.IndexOf(row);

    /// <summary>Opens <paramref name="row"/> and closes the open one; an open row closes.</summary>
    public void Toggle(OptionValueRow row) => Open = IsOpen(row) ? null : row;

    /// <summary>Opens the row at <paramref name="index"/>.</summary>
    public void OpenAt(int index) => Open = _rows[index];

    /// <summary>Adds an empty value at the end and opens it.</summary>
    public void Add()
    {
        _rows.Add(new OptionValueRow(new ResourceOptionValue()));
        Open = _rows[^1];
    }

    /// <summary>Inserts a copy named <paramref name="name"/> directly after the row at <paramref name="index"/> and opens it.</summary>
    public void Duplicate(int index, string name, Func<string, string>? renameTranslation = null)
    {
        var copy = _rows[index].Duplicate(name, renameTranslation);
        _rows.Insert(index + 1, copy);
        Open = copy;
    }

    public void Remove(int index)
    {
        if (IsOpen(_rows[index]))
        {
            Open = null;
        }

        _rows.RemoveAt(index);
    }

    /// <summary>Moves the row at <paramref name="from"/> to position <paramref name="to"/>; out-of-range targets are ignored.</summary>
    public void Move(int from, int to)
    {
        if (from == to || to < 0 || to >= _rows.Count)
        {
            return;
        }

        var row = _rows[from];
        _rows.RemoveAt(from);
        _rows.Insert(to, row);
    }

    /// <summary>Moves <paramref name="row"/> to position <paramref name="to"/>.</summary>
    public void Move(OptionValueRow row, int to) => Move(_rows.IndexOf(row), to);

    /// <summary>The values to save, in the order of the rows.</summary>
    public List<ResourceOptionValue> ToValues() => _rows.Select(r => r.ToValue()).ToList();
}
