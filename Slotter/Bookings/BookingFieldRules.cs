using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.Bookables;

namespace Slotter.Bookings;

/// <summary>A problem of a field definition: <see cref="Index"/> in the list (-1 for the list) and an issue code of <see cref="ResourceIssueCodes"/>.</summary>
public sealed record BookingFieldIssue(int Index, string Code);

/// <summary>One answer as shown: <see cref="By"/> names who gave it for fields answered by both or either side, otherwise null.</summary>
public sealed record BookingFieldAnswer(string? By, string Value, IReadOnlyList<string> Missing)
{
    public override string ToString() => By is null ? Value : $"{By}: {Value}";
}

/// <summary>A field of a booking with its answers, as shown.</summary>
public sealed record BookingFieldRow(string Label, IReadOnlyList<BookingFieldAnswer> Answers);

/// <summary>Validation, order, answers and display of booking fields; free of EF Core and UI code.</summary>
public static class BookingFieldRules
{
    public const string KeyPrefix = "field:";

    /// <summary>Key of a field in <see cref="BookingRequest.Fields"/> and in problem fields; cannot clash with attribute keys.</summary>
    public static string Key(BookingField field) => KeyPrefix + field.Id.ToString(CultureInfo.InvariantCulture);

    /// <summary>Trims and normalizes <paramref name="fields"/> in place and sets the positions, then validates them.</summary>
    public static List<BookingFieldIssue> NormalizeAndValidate(IList<BookingField> fields)
    {
        var issues = new List<BookingFieldIssue>();
        if (fields.Count > BookingField.MaxCount)
        {
            issues.Add(new(-1, ResourceIssueCodes.FieldsTooMany));
        }

        for (var i = 0; i < fields.Count; i++)
        {
            var f = fields[i];
            f.Position = i + 1;
            f.Label = f.Label.Trim();
            f.Url = BookingAttributeRules.Clean(f.Url);
            f.Choices = f.Type is BookingAttributeType.Select or BookingAttributeType.Checklist
                ? f.Choices.Select(c => c.Trim()).Where(c => c.Length > 0).ToList()
                : [];
            if (f.Type != BookingAttributeType.Text)
            {
                f.MaxLength = BookingAttributeDefinition.DefaultMaxLength;
            }

            if (f.Type == BookingAttributeType.Checklist)
            {
                f.Required = false;
            }

            if (f.Phase == BookingFieldPhase.Booking)
            {
                f.FilledBy = BookingFieldFilledBy.User;
            }

            if (f.Label.Length == 0)
            {
                issues.Add(new(i, ResourceIssueCodes.FieldLabelRequired));
            }
            else if (f.Label.Length > BookingField.LabelMaxLength)
            {
                issues.Add(new(i, ResourceIssueCodes.FieldLabelTooLong));
            }

            if (!Enum.IsDefined(f.Type) || !Enum.IsDefined(f.Phase) || !Enum.IsDefined(f.FilledBy)
                || (f.Type == BookingAttributeType.Checklist && f.Phase != BookingFieldPhase.Feedback))
            {
                issues.Add(new(i, ResourceIssueCodes.FieldTypeInvalid));
            }

            if (f.Type == BookingAttributeType.Text && f.MaxLength is < 1 or > BookingField.MaxTextLength)
            {
                issues.Add(new(i, ResourceIssueCodes.FieldMaxLengthOutOfRange));
            }

            var max = f.Type == BookingAttributeType.Checklist ? BookingField.MaxChecklistItems : BookingField.MaxChoices;
            if (f.Type is BookingAttributeType.Select or BookingAttributeType.Checklist
                && (f.Choices.Count == 0 || f.Choices.Count > max || f.Choices.Distinct(StringComparer.Ordinal).Count() != f.Choices.Count
                    || f.Choices.Any(c => c.Length > BookingField.LabelMaxLength)))
            {
                issues.Add(new(i, ResourceIssueCodes.FieldChoicesInvalid));
            }

            if (f.Url is { } url && (url.Length > BookingField.UrlMaxLength || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
                                     || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
            {
                issues.Add(new(i, ResourceIssueCodes.FieldUrlInvalid));
            }
        }

        return issues;
    }

    /// <summary>
    /// Fields of <paramref name="phase"/> for a booking of <paramref name="resource"/>: the fields of its group, then its own, each by
    /// position. Expects <see cref="Resource.BookingFields"/> and the group's fields loaded.
    /// </summary>
    public static List<BookingField> For(Resource resource, BookingFieldPhase phase) =>
        (resource.Group?.BookingFields ?? []).Where(f => f.Phase == phase).OrderBy(f => f.Position)
            .Concat(resource.BookingFields.Where(f => f.Phase == phase).OrderBy(f => f.Position))
            .ToList();

    /// <summary>
    /// Feedback fields <paramref name="giver"/> answers: for the user "user", "both" and "either", for staff "staff", "both" and "either".
    /// </summary>
    public static List<BookingField> AnsweredBy(IEnumerable<BookingField> feedbackFields, BookingFieldGiver giver) =>
        feedbackFields.Where(f => IsAnsweredBy(f, giver)).ToList();

    private static bool IsAnsweredBy(BookingField field, BookingFieldGiver giver) =>
        field.FilledBy is BookingFieldFilledBy.Both or BookingFieldFilledBy.Either
        || field.FilledBy == (giver == BookingFieldGiver.User ? BookingFieldFilledBy.User : BookingFieldFilledBy.Staff);

    /// <summary>
    /// Ids of the fields for either side, which have one shared answer. Decided by the current definition, not by the "given by" stored with
    /// an answer, so a later change of the definition applies to answers given before.
    /// </summary>
    private static HashSet<int> SharedIds(IEnumerable<BookingField> fields) =>
        fields.Where(f => f.FilledBy == BookingFieldFilledBy.Either).Select(f => f.Id).ToHashSet();

    /// <summary>Whether <paramref name="value"/> is the unchecked state of a checkbox or checklist, which the input starts with.</summary>
    private static bool IsUntouched(BookingFieldValue value) => value.Type switch
    {
        BookingAttributeType.Checkbox => value.Value != BookingAttributeRules.True,
        BookingAttributeType.Checklist => Checked(value).Count == 0,
        _ => false,
    };

    /// <summary>The field as attribute definition, so values are checked and entered like booking attributes.</summary>
    public static BookingAttributeDefinition Definition(BookingField field) => new()
    {
        Key = Key(field),
        Label = field.Label,
        Type = field.Type,
        Required = field.Required,
        Url = field.Url,
        MaxLength = field.MaxLength,
        Choices = field.Choices.Select(c => new BookingAttributeChoice { Value = c, Label = c }).ToList(),
    };

    public static List<BookingAttributeDefinition> Definitions(IEnumerable<BookingField> fields) => fields.Select(Definition).ToList();

    /// <summary>
    /// Definitions of the feedback fields <paramref name="giver"/> answers. For the user, fields for "either" are optional: staff can answer
    /// them at completion.
    /// </summary>
    public static List<BookingAttributeDefinition> Definitions(IEnumerable<BookingField> fields, BookingFieldGiver giver) =>
        fields.Select(f =>
        {
            var definition = Definition(f);
            if (giver == BookingFieldGiver.User && f.FilledBy == BookingFieldFilledBy.Either)
            {
                definition.Required = false;
            }

            return definition;
        }).ToList();

    /// <summary>Field problems of the entered values (key → raw value), keyed by <see cref="BookingFields.Attribute"/> of <see cref="Key"/>.</summary>
    public static List<BookingProblem> Check(IEnumerable<BookingField> fields, IReadOnlyDictionary<string, string?>? values) =>
        BookingAttributeRules.Check(Definitions(fields), values ?? new Dictionary<string, string?>());

    /// <summary>Like <see cref="Check(IEnumerable{BookingField}, IReadOnlyDictionary{string, string?}?)"/> for the feedback of <paramref name="giver"/>.</summary>
    public static List<BookingProblem> Check(IEnumerable<BookingField> fields, IReadOnlyDictionary<string, string?>? values, BookingFieldGiver giver) =>
        BookingAttributeRules.Check(Definitions(fields, giver), values ?? new Dictionary<string, string?>());

    /// <summary>
    /// Answers of <paramref name="giver"/> to store for checked input: checkboxes and checklists always, others only if given.
    /// <paramref name="fields"/> are all fields of the phase in display order; the position of an answer is the field's place in this list,
    /// so answers of both sides sort together. Fields the giver does not answer (see <see cref="AnsweredBy"/>) are skipped.
    /// </summary>
    public static List<BookingFieldValue> Resolve(IReadOnlyList<BookingField> fields, IReadOnlyDictionary<string, string?>? values,
        BookingFieldGiver giver, string? giverId)
    {
        values ??= new Dictionary<string, string?>();
        var result = new List<BookingFieldValue>();
        for (var i = 0; i < fields.Count; i++)
        {
            var f = fields[i];
            if (!IsAnsweredBy(f, giver))
            {
                continue;
            }

            var value = BookingAttributeRules.Clean(values.GetValueOrDefault(Key(f)));
            value = f.Type switch
            {
                BookingAttributeType.Checkbox => value == BookingAttributeRules.True ? BookingAttributeRules.True : BookingAttributeRules.False,
                BookingAttributeType.Checklist => BookingAttributeRules.ChecklistValue(f.Choices, BookingAttributeRules.ChecklistItems(value) ?? []),
                _ => value,
            };
            if (value is null)
            {
                continue;
            }

            result.Add(new BookingFieldValue
            {
                FieldId = f.Id,
                Position = i + 1,
                Label = f.Label,
                Type = f.Type,
                Value = value,
                Items = f.Type == BookingAttributeType.Checklist ? [.. f.Choices] : [],
                Phase = f.Phase,
                FilledBy = f.FilledBy,
                GivenBy = giver,
                GivenById = giverId,
            });
        }

        return result;
    }

    /// <summary>
    /// Replaces the answers of <paramref name="giver"/> in <paramref name="phase"/> to the fields in <paramref name="answered"/> with
    /// <paramref name="values"/>, in place, and returns the answers it added or changed. Answers of the other side and of fields not in the
    /// list stay. Rows are updated in place. A field for either side has one shared answer, whoever gave it:
    /// <list type="bullet">
    /// <item>a changed value replaces it and names <paramref name="giver"/>, an unchanged one keeps who gave it;</item>
    /// <item>with <paramref name="shown"/>, the answers the giver saw, a stored answer whose value the giver kept as shown stays as stored,
    /// even if the other side changed it meanwhile;</item>
    /// <item>the user's unchecked checkbox or checklist is no answer while none is stored, so staff can still give it.</item>
    /// </list>
    /// </summary>
    public static List<BookingFieldValue> Apply(List<BookingFieldValue> stored, IEnumerable<BookingField> answered,
        IReadOnlyList<BookingFieldValue> values, BookingFieldPhase phase, BookingFieldGiver giver, IReadOnlyList<BookingFieldValue>? shown = null)
    {
        var fields = answered.ToList();
        var ids = fields.Select(f => f.Id).ToHashSet();
        var shared = SharedIds(fields);
        bool Owned(BookingFieldValue v, int? fieldId) =>
            v.Phase == phase && v.FieldId == fieldId && fieldId is { } id && ids.Contains(id) && (v.GivenBy == giver || shared.Contains(id));
        string? Value(IEnumerable<BookingFieldValue> list, int id) => list.FirstOrDefault(v => v.FieldId == id)?.Value;

        var kept = shown is null
            ? []
            : shared.Where(id => stored.Any(v => Owned(v, id)) && Value(values, id) == Value(shown, id)).ToHashSet();
        stored.RemoveAll(v => Owned(v, v.FieldId) && !kept.Contains(v.FieldId!.Value) && values.All(n => n.FieldId != v.FieldId));
        var applied = new List<BookingFieldValue>();
        foreach (var value in values.Where(v => v.FieldId is not { } id || !kept.Contains(id)))
        {
            var existing = stored.FirstOrDefault(v => Owned(v, value.FieldId));
            if (existing is null)
            {
                if (giver == BookingFieldGiver.User && value.FieldId is { } id && shared.Contains(id) && IsUntouched(value))
                {
                    continue;
                }

                stored.Add(value);
                applied.Add(value);
                continue;
            }

            // A field changed from "both" to "either" may still have an answer of each side: the first one becomes the shared answer.
            stored.RemoveAll(v => v != existing && Owned(v, value.FieldId));
            if (existing.Value != value.Value)
            {
                (existing.Label, existing.Type, existing.Value, existing.Items, existing.FilledBy, existing.GivenBy, existing.GivenById) =
                    (value.Label, value.Type, value.Value, value.Items, value.FilledBy, value.GivenBy, value.GivenById);
                applied.Add(existing);
            }

            existing.Position = value.Position;
        }

        return applied;
    }

    /// <summary>
    /// Raw input values (key → value) of the stored answers of <paramref name="giver"/> in <paramref name="phase"/>, including shared answers
    /// to the fields for either side among <paramref name="fields"/> (the current fields of the phase), whoever gave them.
    /// </summary>
    public static Dictionary<string, string?> Inputs(IEnumerable<BookingFieldValue> stored, IEnumerable<BookingField> fields, BookingFieldPhase phase,
        BookingFieldGiver giver) =>
        Own(stored, fields, phase, giver).Where(v => v.FieldId is not null)
            .GroupBy(v => v.FieldId!.Value)
            .ToDictionary(g => KeyPrefix + g.Key.ToString(CultureInfo.InvariantCulture),
                g => (string?)(g.FirstOrDefault(v => v.GivenBy == giver) ?? g.First()).Value);

    /// <summary>
    /// Stored answers in <paramref name="phase"/> that <paramref name="giver"/> gave or shares: theirs and those to the fields for either side
    /// among <paramref name="fields"/> (the current fields of the phase).
    /// </summary>
    public static List<BookingFieldValue> Own(IEnumerable<BookingFieldValue> stored, IEnumerable<BookingField> fields, BookingFieldPhase phase,
        BookingFieldGiver giver)
    {
        var shared = SharedIds(fields);
        return stored.Where(v => v.Phase == phase && (v.GivenBy == giver || (v.FieldId is { } id && shared.Contains(id)))).ToList();
    }

    /// <summary>Display value: Yes/No for checkboxes, the checked items for checklists, otherwise the value.</summary>
    public static string Format(BookingFieldValue value, IStringLocalizer localizer) => value.Type switch
    {
        BookingAttributeType.Checkbox => localizer[value.Value == BookingAttributeRules.True ? "Booking_Value_Yes" : "Booking_Value_No"],
        BookingAttributeType.Checklist => Checked(value) is { Count: > 0 } items ? string.Join(", ", items) : localizer["Booking_Value_NoneChecked"],
        _ => value.Value,
    };

    /// <summary>Items of a checklist answer that were not checked.</summary>
    public static List<string> Missing(BookingFieldValue value)
    {
        if (value.Type != BookingAttributeType.Checklist)
        {
            return [];
        }

        var done = Checked(value).ToHashSet(StringComparer.Ordinal);
        return value.Items.Where(i => !done.Contains(i)).ToList();
    }

    /// <summary>"Label: value" lines by position, for history and email.</summary>
    public static List<string> Lines(IEnumerable<BookingFieldValue> values, IStringLocalizer localizer) =>
        values.OrderBy(v => v.Position).ThenBy(v => v.GivenBy).Select(v => $"{v.Label}: {Format(v, localizer)}").ToList();

    /// <summary>
    /// Rows of <paramref name="values"/>: one per field, by position, with the user's answer before the staff answer. Answers to fields of
    /// both or either side name who gave them (<paramref name="name"/> of <see cref="BookingFieldValue.GivenById"/>).
    /// </summary>
    public static List<BookingFieldRow> Rows(IEnumerable<BookingFieldValue> values, Func<string?, string> name, IStringLocalizer localizer) =>
        values.GroupBy(v => (v.FieldId, Label: v.FieldId is null ? v.Label : null, Position: v.FieldId is null ? v.Position : 0))
            .OrderBy(g => g.Min(v => v.Position))
            .Select(g => new BookingFieldRow(
                g.OrderBy(v => v.GivenBy).First().Label,
                g.OrderBy(v => v.GivenBy)
                    .Select(v => new BookingFieldAnswer(v.FilledBy is BookingFieldFilledBy.Both or BookingFieldFilledBy.Either ? name(v.GivenById) : null, Format(v, localizer), Missing(v)))
                    .ToList()))
            .ToList();

    private static List<string> Checked(BookingFieldValue value) => BookingAttributeRules.ChecklistItems(value.Value) ?? [];
}

/// <summary>Brings stored field definitions in line with edited ones, keeping ids so stored answers stay linked.</summary>
public static class BookingFieldSync
{
    /// <summary>
    /// Updates rows of <paramref name="to"/> with the same id, adds new ones (id 0 or unknown) and removes the others. Returns the removed
    /// rows, which the caller deletes: a field belongs to a resource or a group, so removing it from the list alone would orphan it.
    /// </summary>
    public static List<BookingField> Apply(IReadOnlyList<BookingField> from, List<BookingField> to)
    {
        var keep = from.Where(f => f.Id != 0).Select(f => f.Id).ToHashSet();
        var removed = to.Where(f => !keep.Contains(f.Id)).ToList();
        to.RemoveAll(removed.Contains);
        foreach (var f in from)
        {
            var target = f.Id == 0 ? null : to.FirstOrDefault(t => t.Id == f.Id);
            if (target is null)
            {
                target = new BookingField();
                to.Add(target);
            }

            (target.Position, target.Label, target.Type, target.Required, target.MaxLength, target.Choices, target.Url, target.Phase, target.FilledBy) =
                (f.Position, f.Label, f.Type, f.Required, f.MaxLength, [.. f.Choices], f.Url, f.Phase, f.FilledBy);
        }

        return removed;
    }
}
