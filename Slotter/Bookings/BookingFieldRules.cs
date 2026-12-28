using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.Bookables;

namespace Slotter.Bookings;

/// <summary>A problem of a field definition: <see cref="Index"/> in the list (-1 for the list) and an issue code of <see cref="ResourceIssueCodes"/>.</summary>
public sealed record BookingFieldIssue(int Index, string Code, string? Name = null);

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

    /// <summary>Trims and normalizes <paramref name="f"/> in place, then returns its issue codes (<see cref="ResourceIssueCodes"/>).</summary>
    public static List<string> NormalizeAndValidate(BookingField f)
    {
        var issues = new List<string>();
        f.Name = f.Name.Trim();
        f.NormalizedName = Resource.Normalize(f.Name);
        f.Label = f.Label.Trim();
        f.Url = BookingAttributeRules.Clean(f.Url);
        f.Choices = f.Type is BookingAttributeType.Select or BookingAttributeType.Checklist
            ? f.Choices.Select(c => c.Trim()).Where(c => c.Length > 0).ToList()
            : [];
        if (f.Type != BookingAttributeType.Text)
        {
            f.MaxLength = BookingAttributeDefinition.DefaultMaxLength;
        }

        if (f.Phase == BookingFieldPhase.Booking)
        {
            f.FilledBy = BookingFieldFilledBy.User;
        }
        else if (f.Phase == BookingFieldPhase.HandOver)
        {
            f.FilledBy = BookingFieldFilledBy.Staff;
        }

        if (f.Name.Length == 0)
        {
            issues.Add(ResourceIssueCodes.FieldNameRequired);
        }
        else if (f.Name.Length > BookingField.NameMaxLength)
        {
            issues.Add(ResourceIssueCodes.FieldNameTooLong);
        }

        if (f.Label.Length == 0)
        {
            issues.Add(ResourceIssueCodes.FieldLabelRequired);
        }
        else if (f.Label.Length > BookingField.LabelMaxLength)
        {
            issues.Add(ResourceIssueCodes.FieldLabelTooLong);
        }

        if (!Enum.IsDefined(f.Type) || !Enum.IsDefined(f.Phase) || !Enum.IsDefined(f.FilledBy)
            || (f.Type == BookingAttributeType.Checklist && f.Phase == BookingFieldPhase.Booking))
        {
            issues.Add(ResourceIssueCodes.FieldTypeInvalid);
        }

        if (f.Type == BookingAttributeType.Text && f.MaxLength is < 1 or > BookingField.MaxTextLength)
        {
            issues.Add(ResourceIssueCodes.FieldMaxLengthOutOfRange);
        }

        var max = f.Type == BookingAttributeType.Checklist ? BookingField.MaxChecklistItems : BookingField.MaxChoices;
        if (f.Type is BookingAttributeType.Select or BookingAttributeType.Checklist
            && (f.Choices.Count == 0 || f.Choices.Count > max || f.Choices.Distinct(StringComparer.Ordinal).Count() != f.Choices.Count
                || f.Choices.Any(c => c.Length > BookingField.LabelMaxLength)))
        {
            issues.Add(ResourceIssueCodes.FieldChoicesInvalid);
        }

        if (f.Url is { } url && (url.Length > BookingField.UrlMaxLength || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
                                 || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
        {
            issues.Add(ResourceIssueCodes.FieldUrlInvalid);
        }

        return issues;
    }

    /// <summary>
    /// Sets the positions of <paramref name="assignments"/>, normalizes and checks new fields (<see cref="BookingFieldAssignment.Field"/>
    /// with id 0) and checks the list: at most <see cref="BookingField.MaxCount"/>, each existing field once. "Required" is cleared for
    /// checklists whose field is loaded.
    /// </summary>
    public static List<BookingFieldIssue> NormalizeAndValidate(IList<BookingFieldAssignment> assignments)
    {
        var issues = new List<BookingFieldIssue>();
        if (assignments.Count > BookingField.MaxCount)
        {
            issues.Add(new(-1, ResourceIssueCodes.FieldsTooMany));
        }

        var seen = new HashSet<int>();
        var newNames = new HashSet<string>();
        for (var i = 0; i < assignments.Count; i++)
        {
            var a = assignments[i];
            a.Position = i + 1;
            if (a.Field is { Id: 0 } created)
            {
                a.FieldId = 0;
                issues.AddRange(NormalizeAndValidate(created).Select(code => new BookingFieldIssue(i, code)));
                if (created.Name.Length > 0 && !newNames.Add(created.NormalizedName))
                {
                    issues.Add(new(i, ResourceIssueCodes.FieldNameDuplicate, created.Name));
                }
            }
            else if (a.FieldId == 0 || !seen.Add(a.FieldId))
            {
                issues.Add(new(i, a.FieldId == 0 ? ResourceIssueCodes.FieldNotChosen : ResourceIssueCodes.FieldAssignedTwice));
            }

            if (a.Field?.Type == BookingAttributeType.Checklist)
            {
                a.Required = false;
            }
        }

        return issues;
    }

    /// <summary>
    /// Fields of <paramref name="phase"/> for a booking of <paramref name="resource"/>: the fields of its group, then its own, each by
    /// position, as copies with "required" of the assignment. A field assigned to both is listed once, at the group's position, and
    /// required if either assignment is. Expects the assignments of the resource and its group loaded with their fields.
    /// </summary>
    public static List<BookingField> For(Resource resource, BookingFieldPhase phase)
    {
        var assignments = (resource.Group?.FieldAssignments ?? []).OrderBy(a => a.Position)
            .Concat(resource.FieldAssignments.OrderBy(a => a.Position))
            .Where(a => a.Field?.Phase == phase)
            .ToList();
        return assignments.GroupBy(a => a.FieldId)
            .Select(g => g.First().Field!.WithRequired(g.Any(a => a.Required)))
            .ToList();
    }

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

/// <summary>Brings stored field assignments in line with edited ones.</summary>
public static class BookingFieldSync
{
    /// <summary>
    /// Updates the assignment of each field in <paramref name="to"/> that is still in <paramref name="from"/>, adds the others and removes the
    /// rest. Returns the removed rows, which the caller deletes. New fields (<see cref="BookingFieldAssignment.Field"/> with id 0) are added
    /// with their assignment.
    /// </summary>
    public static List<BookingFieldAssignment> Apply(IReadOnlyList<BookingFieldAssignment> from, List<BookingFieldAssignment> to)
    {
        var keep = from.Where(a => a.FieldId != 0).Select(a => a.FieldId).ToHashSet();
        var removed = to.Where(a => !keep.Contains(a.FieldId)).ToList();
        to.RemoveAll(removed.Contains);
        foreach (var a in from)
        {
            var target = a.FieldId == 0 ? null : to.FirstOrDefault(t => t.FieldId == a.FieldId);
            if (target is null)
            {
                target = a.FieldId == 0 ? new BookingFieldAssignment { Field = a.Field } : new BookingFieldAssignment { FieldId = a.FieldId };
                to.Add(target);
            }

            (target.Position, target.Required) = (a.Position, a.Required);
        }

        return removed;
    }
}
