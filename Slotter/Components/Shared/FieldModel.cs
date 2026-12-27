using Slotter.Bookings;
using Slotter.Events;

namespace Slotter.Components.Shared;

/// <summary>An editable registration question or booking field in <see cref="FieldListEditor"/>; choices and checklist items one per line.</summary>
public sealed class FieldModel
{
    /// <summary>Internal name of a booking field; unused for registration questions.</summary>
    public string? Name { get; set; }

    public string? Label { get; set; }

    public BookingAttributeType Type { get; set; } = BookingAttributeType.Checkbox;

    public bool Required { get; set; }

    public int MaxLength { get; set; } = BookingAttributeDefinition.DefaultMaxLength;

    public string? Choices { get; set; }

    public string? Url { get; set; }

    public BookingFieldPhase Phase { get; set; }

    public BookingFieldFilledBy FilledBy { get; set; }

    /// <summary>Id of the stored booking field; 0 for a new one.</summary>
    public int Id { get; set; }

    public List<string> ChoiceList() =>
        (Choices ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    public static FieldModel From(EventQuestion q) => new()
    {
        Label = q.Label, Type = q.Type, Required = q.Required, MaxLength = q.MaxLength, Choices = string.Join("\n", q.Choices), Url = q.Url,
    };

    public static FieldModel From(EventQuestionInput q) => new()
    {
        Label = q.Label, Type = q.Type, Required = q.Required, MaxLength = q.MaxLength ?? BookingAttributeDefinition.DefaultMaxLength,
        Choices = string.Join("\n", q.Choices ?? []), Url = q.Url,
    };

    public EventQuestionInput ToInput() => new(Label, Type, Required, MaxLength, ChoiceList(), Url);

    public static FieldModel From(BookingField f) => new()
    {
        Id = f.Id, Name = f.Name, Label = f.Label, Type = f.Type, Required = f.Required, MaxLength = f.MaxLength, Choices = string.Join("\n", f.Choices),
        Url = f.Url, Phase = f.Phase, FilledBy = f.FilledBy,
    };

    /// <summary>The field to save; normalized and checked by <see cref="BookingFieldRules"/>.</summary>
    public BookingField ToField() => new()
    {
        Id = Id, Name = Name ?? "", Label = Label ?? "", Type = Type, Required = Required, MaxLength = MaxLength, Choices = ChoiceList(),
        Url = Url, Phase = Phase, FilledBy = FilledBy,
    };
}
