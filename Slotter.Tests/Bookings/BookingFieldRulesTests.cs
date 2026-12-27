using Microsoft.Extensions.Localization;
using Slotter.Bookables;
using Slotter.Bookings;

namespace Slotter.Tests.Bookings;

public sealed class BookingFieldRulesTests
{
    private sealed class Localizer : IStringLocalizer
    {
        public LocalizedString this[string name] => new(name, name switch
        {
            "Booking_Value_Yes" => "yes",
            "Booking_Value_No" => "no",
            "Booking_Value_NoneChecked" => "none",
            _ => name,
        });

        public LocalizedString this[string name, params object[] arguments] => this[name];

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }

    private static readonly Localizer L = new();

    private static BookingField Field(int id, string label, BookingAttributeType type = BookingAttributeType.Text,
        BookingFieldPhase phase = BookingFieldPhase.Booking, BookingFieldFilledBy by = BookingFieldFilledBy.User, params string[] choices) =>
        new() { Id = id, Name = label, Label = label, Type = type, Phase = phase, FilledBy = by, Choices = [.. choices] };

    private static BookingFieldAssignment Assigned(BookingField field, int position = 1, bool required = false) =>
        new() { FieldId = field.Id, Field = field, Position = position, Required = required };

    private static List<string> Codes(IEnumerable<BookingFieldIssue> issues) => issues.Select(i => $"{i.Index}:{i.Code}").ToList();

    [Fact]
    public void Valid_fields_are_normalized()
    {
        var text = new BookingField { Name = " Cost centre ", Label = " Cost centre ", Type = BookingAttributeType.Text, MaxLength = 20, Url = " ", Phase = BookingFieldPhase.Booking, FilledBy = BookingFieldFilledBy.Both };
        var parts = new BookingField { Name = "Parts", Label = "Parts", Type = BookingAttributeType.Checklist, MaxLength = 5, Choices = [" Body ", "", "Lens"], Phase = BookingFieldPhase.Feedback, FilledBy = BookingFieldFilledBy.Staff };
        var ok = new BookingField { Name = "Ok", Label = "Ok", Type = BookingAttributeType.Checkbox, Choices = ["x"], Phase = BookingFieldPhase.Feedback };

        Assert.All(new[] { text, parts, ok }, f => Assert.Empty(BookingFieldRules.NormalizeAndValidate(f)));

        Assert.Equal(("Cost centre", (string?)null, BookingFieldFilledBy.User, 20), (text.Label, text.Url, text.FilledBy, text.MaxLength));
        Assert.Equal(BookingAttributeDefinition.DefaultMaxLength, parts.MaxLength);
        Assert.Equal(["Body", "Lens"], parts.Choices);
        Assert.Empty(ok.Choices);
    }

    [Fact]
    public void Invalid_fields_report_one_issue_per_problem()
    {
        List<BookingField> fields =
        [
            new() { Name = " ", Label = " " },
            new() { Name = new string('x', BookingField.NameMaxLength + 1), Label = new string('x', BookingField.LabelMaxLength + 1), Type = BookingAttributeType.Text, MaxLength = 0 },
            new() { Name = "Parts", Label = "Parts", Type = BookingAttributeType.Checklist, Choices = ["Body"], Phase = BookingFieldPhase.Booking },
            new() { Name = "Pick", Label = "Pick", Type = BookingAttributeType.Select, Choices = ["a", "a"] },
            new() { Name = "Items", Label = "Items", Type = BookingAttributeType.Checklist, Phase = BookingFieldPhase.Feedback },
            new() { Name = "Link", Label = "Link", Url = "ftp://example.org" },
            new() { Name = "Phase", Label = "Phase", Phase = (BookingFieldPhase)7 },
            new() { Name = " pick", Label = "Pick 2" },
        ];

        Assert.Equal(
            ["0:FieldNameRequired", "0:FieldLabelRequired", "1:FieldNameTooLong", "1:FieldLabelTooLong", "1:FieldMaxLengthOutOfRange", "2:FieldTypeInvalid",
                "3:FieldChoicesInvalid", "4:FieldChoicesInvalid", "5:FieldUrlInvalid", "6:FieldTypeInvalid", "7:FieldNameDuplicate"],
            Codes(BookingFieldRules.NormalizeAndValidate(fields.Select(BookingFieldAssignment.New).ToList())));
    }

    [Fact]
    public void Assignments_are_numbered_and_checked()
    {
        var parts = Field(2, "Parts", BookingAttributeType.Checklist, BookingFieldPhase.Feedback);
        List<BookingFieldAssignment> assignments =
        [
            Assigned(Field(1, "Purpose"), position: 9),
            Assigned(parts, required: true),
            new() { FieldId = 1 },
            new() { FieldId = 0 },
            BookingFieldAssignment.New(new BookingField { Name = " New ", Label = " New ", Required = true }),
        ];

        Assert.Equal(["2:FieldAssignedTwice", "3:FieldNotChosen"], Codes(BookingFieldRules.NormalizeAndValidate(assignments)));
        Assert.Equal([1, 2, 3, 4, 5], assignments.Select(a => a.Position));
        Assert.False(assignments[1].Required);
        Assert.Equal(("New", true), (assignments[4].Field!.Label, assignments[4].Required));
    }

    [Fact]
    public void More_than_the_maximum_is_rejected_for_the_list()
    {
        var assignments = Enumerable.Range(1, BookingField.MaxCount + 1).Select(i => Assigned(Field(i, $"F{i}"))).ToList();

        Assert.Equal(["-1:FieldsTooMany"], Codes(BookingFieldRules.NormalizeAndValidate(assignments)));
    }

    [Fact]
    public void Resource_issues_name_the_row_or_the_list()
    {
        var issues = ResourceFields.Issues([new BookingFieldIssue(-1, "A"), new BookingFieldIssue(2, "B"),
            new BookingFieldIssue(3, ResourceIssueCodes.FieldNameDuplicate, "Paid by")]).ToList();

        Assert.Equal([(ResourceFields.BookingFields, "A"), ("BookingField[2]", "B"), ("BookingField[3].Name", ResourceIssueCodes.FieldNameDuplicate)],
            issues.Select(i => (i.Field, i.Code)));
        Assert.Equal(["Paid by"], issues[2].Args);
    }

    [Fact]
    public void Group_fields_come_first()
    {
        var group = new ResourceGroup
        {
            Id = 1,
            FieldAssignments = [Assigned(Field(1, "Purpose"), 2), Assigned(Field(2, "Project"), 1), Assigned(Field(3, "Defects", phase: BookingFieldPhase.Feedback))],
        };
        var printer = new Resource { Id = 10, Group = group, FieldAssignments = [Assigned(Field(4, "Material colour"))] };
        var single = new Resource { Id = 12, FieldAssignments = [Assigned(Field(6, "Room"))] };

        Assert.Equal(["Project", "Purpose", "Material colour"], BookingFieldRules.For(printer, BookingFieldPhase.Booking).Select(f => f.Label));
        Assert.Equal(["Defects"], BookingFieldRules.For(printer, BookingFieldPhase.Feedback).Select(f => f.Label));
        Assert.Equal(["Room"], BookingFieldRules.For(single, BookingFieldPhase.Booking).Select(f => f.Label));
    }

    [Fact]
    public void A_field_of_group_and_resource_is_asked_once_and_required_if_either_is()
    {
        var paidBy = Field(1, "Paid by", BookingAttributeType.Select, choices: ["Invoice"]);
        var group = new ResourceGroup { Id = 1, FieldAssignments = [Assigned(paidBy, 1), Assigned(Field(2, "Purpose"), 2)] };
        var printer = new Resource { Id = 10, Group = group, FieldAssignments = [Assigned(Field(3, "Colour")), Assigned(paidBy, 2, required: true)] };

        var fields = BookingFieldRules.For(printer, BookingFieldPhase.Booking);

        Assert.Equal([("Paid by", true), ("Purpose", false), ("Colour", false)], fields.Select(f => (f.Label, f.Required)));
        Assert.False(paidBy.Required);
        Assert.NotSame(paidBy, fields[0]);
    }

    [Fact]
    public void Each_side_answers_its_fields_and_both()
    {
        List<BookingField> fields =
        [
            Field(1, "U", by: BookingFieldFilledBy.User), Field(2, "S", by: BookingFieldFilledBy.Staff), Field(3, "B", by: BookingFieldFilledBy.Both),
            Field(4, "E", by: BookingFieldFilledBy.Either),
        ];

        Assert.Equal(["U", "B", "E"], BookingFieldRules.AnsweredBy(fields, BookingFieldGiver.User).Select(f => f.Label));
        Assert.Equal(["S", "B", "E"], BookingFieldRules.AnsweredBy(fields, BookingFieldGiver.Staff).Select(f => f.Label));
    }

    [Fact]
    public void Required_field_for_either_side_is_optional_for_the_user_only()
    {
        var either = Field(1, "Condition", phase: BookingFieldPhase.Feedback, by: BookingFieldFilledBy.Either);
        either.Required = true;
        var user = Field(2, "Feedback", phase: BookingFieldPhase.Feedback, by: BookingFieldFilledBy.User);
        user.Required = true;

        Assert.Equal([false, true], BookingFieldRules.Definitions([either, user], BookingFieldGiver.User).Select(d => d.Required));
        Assert.Equal(["Attribute:field:2"], BookingFieldRules.Check([either, user], null, BookingFieldGiver.User).Select(p => p.Field));
        Assert.Equal(["Attribute:field:1"], BookingFieldRules.Check([either], null, BookingFieldGiver.Staff).Select(p => p.Field));
    }

    [Fact]
    public void Apply_keeps_one_shared_answer_for_either_side()
    {
        var condition = Field(1, "Condition", phase: BookingFieldPhase.Feedback, by: BookingFieldFilledBy.Either);
        var note = Field(2, "Note", phase: BookingFieldPhase.Feedback, by: BookingFieldFilledBy.Either);
        List<BookingFieldValue> stored = [];
        void Give(BookingFieldGiver giver, string id, params (string Key, string? Value)[] values)
        {
            var input = values.ToDictionary(v => v.Key, v => v.Value);
            BookingFieldRules.Apply(stored, [condition, note], BookingFieldRules.Resolve([condition, note], input, giver, id),
                BookingFieldPhase.Feedback, giver);
        }

        Give(BookingFieldGiver.User, "j", ("field:1", "Lens was dirty"), ("field:2", "Loud"));
        // Staff see the shared answers and keep the first unchanged: it still names the user.
        Assert.Equal(new Dictionary<string, string?> { ["field:1"] = "Lens was dirty", ["field:2"] = "Loud" },
            BookingFieldRules.Inputs(stored, [condition, note], BookingFieldPhase.Feedback, BookingFieldGiver.Staff));
        Give(BookingFieldGiver.Staff, "d", ("field:1", "Lens was dirty"), ("field:2", "Quiet"));
        Assert.Equal([(1, BookingFieldGiver.User, "j", "Lens was dirty"), (2, BookingFieldGiver.Staff, "d", "Quiet")],
            stored.Select(v => (v.FieldId!.Value, v.GivenBy, v.GivenById, v.Value)));
        Assert.Equal(2, BookingFieldRules.Own(stored, [condition, note], BookingFieldPhase.Feedback, BookingFieldGiver.User).Count);

        // Clearing a shared answer removes it, whoever gave it.
        Give(BookingFieldGiver.User, "j", ("field:1", "Lens was dirty"));
        Assert.Equal([1], stored.Select(v => v.FieldId!.Value));
    }

    /// <summary>The user's answer as stored before completion while the field had <paramref name="by"/>.</summary>
    private static BookingFieldValue UserAnswer(string value, BookingFieldFilledBy by) => new()
    {
        FieldId = 1, Position = 1, Label = "Condition", Type = BookingAttributeType.Text, Value = value, Phase = BookingFieldPhase.Feedback,
        FilledBy = by, GivenBy = BookingFieldGiver.User, GivenById = "j",
    };

    private static List<BookingFieldValue> Complete(List<BookingFieldValue> stored, BookingField field, Dictionary<string, string?> input,
        Dictionary<string, string?>? shown)
    {
        var resolve = (Dictionary<string, string?>? values) => BookingFieldRules.Resolve([field], values, BookingFieldGiver.Staff, "d");
        return BookingFieldRules.Apply(stored, [field], resolve(input), BookingFieldPhase.Feedback, BookingFieldGiver.Staff,
            shown is null ? null : resolve(shown));
    }

    [Fact]
    public void Field_changed_from_both_to_either_shares_the_users_answer()
    {
        var condition = Field(1, "Condition", phase: BookingFieldPhase.Feedback, by: BookingFieldFilledBy.Either);
        List<BookingFieldValue> stored = [UserAnswer("Lens was dirty", BookingFieldFilledBy.Both)];

        // Staff see the user's answer as the shared one and keep it by leaving it as shown.
        var shown = BookingFieldRules.Inputs(stored, [condition], BookingFieldPhase.Feedback, BookingFieldGiver.Staff);
        Assert.Equal(new Dictionary<string, string?> { ["field:1"] = "Lens was dirty" }, shown);
        Assert.Single(BookingFieldRules.Own(stored, [condition], BookingFieldPhase.Feedback, BookingFieldGiver.Staff));
        Assert.Empty(Complete(stored, condition, new(shown), shown));

        var value = Assert.Single(stored);
        Assert.Equal(("Lens was dirty", BookingFieldGiver.User, "j"), (value.Value, value.GivenBy, value.GivenById));
    }

    [Fact]
    public void Field_changed_from_either_to_both_keeps_the_users_answer_apart()
    {
        var condition = Field(1, "Condition", phase: BookingFieldPhase.Feedback, by: BookingFieldFilledBy.Both);
        List<BookingFieldValue> stored = [UserAnswer("Lens was dirty", BookingFieldFilledBy.Either)];

        // Staff do not see the user's answer as theirs; their answer is added next to it.
        Assert.Empty(BookingFieldRules.Inputs(stored, [condition], BookingFieldPhase.Feedback, BookingFieldGiver.Staff));
        Assert.Empty(BookingFieldRules.Own(stored, [condition], BookingFieldPhase.Feedback, BookingFieldGiver.Staff));
        Assert.Empty(Complete(stored, condition, [], []));
        Assert.Single(Complete(stored, condition, new() { ["field:1"] = "Checked" }, []));

        Assert.Equal([(BookingFieldGiver.User, "Lens was dirty"), (BookingFieldGiver.Staff, "Checked")], stored.Select(v => (v.GivenBy, v.Value)));
    }

    [Fact]
    public void Shared_answer_kept_as_shown_stays_as_stored_meanwhile()
    {
        var condition = Field(1, "Condition", phase: BookingFieldPhase.Feedback, by: BookingFieldFilledBy.Either);
        List<BookingFieldValue> stored = [UserAnswer("old", BookingFieldFilledBy.Either)];
        var shown = BookingFieldRules.Inputs(stored, [condition], BookingFieldPhase.Feedback, BookingFieldGiver.Staff);
        stored[0].Value = "new";

        Assert.Empty(Complete(stored, condition, new(shown), shown));
        Assert.Equal(("new", BookingFieldGiver.User), (stored[0].Value, stored[0].GivenBy));

        // A value staff changed from the one shown replaces the shared answer.
        var given = Assert.Single(Complete(stored, condition, new() { ["field:1"] = "Lens cleaned" }, shown));
        Assert.Same(stored.Single(), given);
        Assert.Equal(("Lens cleaned", BookingFieldGiver.Staff, "d"), (given.Value, given.GivenBy, given.GivenById));
    }

    [Fact]
    public void Shared_answer_kept_as_shown_is_given_by_staff_when_none_is_stored()
    {
        var done = Field(1, "Done", BookingAttributeType.Checkbox, BookingFieldPhase.Feedback, BookingFieldFilledBy.Either);
        List<BookingFieldValue> stored = [];

        var given = Assert.Single(Complete(stored, done, [], []));
        Assert.Equal((BookingAttributeRules.False, BookingFieldGiver.Staff), (given.Value, given.GivenBy));
    }

    [Fact]
    public void Untouched_checkbox_or_checklist_for_either_side_is_no_answer_of_the_user()
    {
        var done = Field(1, "Done", BookingAttributeType.Checkbox, BookingFieldPhase.Feedback, BookingFieldFilledBy.Either);
        var parts = Field(2, "Parts", BookingAttributeType.Checklist, BookingFieldPhase.Feedback, BookingFieldFilledBy.Either, choices: ["Body", "Lens"]);
        var both = Field(3, "Clean", BookingAttributeType.Checkbox, BookingFieldPhase.Feedback, BookingFieldFilledBy.Both);
        done.Required = true;
        List<BookingField> fields = [done, parts, both];
        List<BookingFieldValue> stored = [];
        void Give(Dictionary<string, string?> input) =>
            BookingFieldRules.Apply(stored, fields, BookingFieldRules.Resolve(fields, input, BookingFieldGiver.User, "j"),
                BookingFieldPhase.Feedback, BookingFieldGiver.User);

        Assert.Empty(BookingFieldRules.Check(fields, null, BookingFieldGiver.User));
        Give([]);
        Assert.Equal([3], stored.Select(v => v.FieldId!.Value));

        Give(new() { ["field:1"] = "true", ["field:2"] = "[\"Lens\"]" });
        Assert.Equal([(3, "false"), (1, "true"), (2, "[\"Lens\"]")], stored.Select(v => (v.FieldId!.Value, v.Value)));

        // Once stored, unchecking is a change of the answer.
        Give([]);
        Assert.Equal([(3, "false"), (1, "false"), (2, "[]")], stored.Select(v => (v.FieldId!.Value, v.Value)));
    }

    [Fact]
    public void Check_reports_required_and_unknown_checklist_items_at_the_field()
    {
        var cost = Field(1, "Cost centre");
        cost.Required = true;
        var parts = Field(2, "Parts", BookingAttributeType.Checklist, BookingFieldPhase.Feedback, choices: ["Body", "Lens"]);

        var problems = BookingFieldRules.Check([cost, parts], new Dictionary<string, string?> { ["field:2"] = "[\"Body\",\"Charger\"]" });

        Assert.Equal([(BookingProblemCode.AttributeRequired, "Attribute:field:1"), (BookingProblemCode.AttributeInvalid, "Attribute:field:2")],
            problems.Select(p => (p.Code, p.Field)));
        Assert.Equal(BookingProblemCode.AttributeInvalid,
            BookingFieldRules.Check([parts], new Dictionary<string, string?> { ["field:2"] = "not json" }).Single().Code);
        Assert.Empty(BookingFieldRules.Check([parts], null));
    }

    [Fact]
    public void Resolve_stores_checkboxes_and_checklists_always_and_text_only_if_given()
    {
        List<BookingField> fields =
        [
            Field(1, "Cost centre", by: BookingFieldFilledBy.Staff), Field(2, "Note", by: BookingFieldFilledBy.Staff),
            Field(3, "Complete", BookingAttributeType.Checkbox, by: BookingFieldFilledBy.Staff),
            Field(4, "Feedback", BookingAttributeType.Checkbox, BookingFieldPhase.Feedback, BookingFieldFilledBy.User),
            Field(5, "Parts", BookingAttributeType.Checklist, BookingFieldPhase.Feedback, BookingFieldFilledBy.Both, choices: ["Body", "Lens", "Charger"]),
        ];
        var values = new Dictionary<string, string?> { ["field:1"] = " 4711 ", ["field:2"] = " ", ["field:4"] = "true", ["field:5"] = "[\"Lens\",\"Body\"]" };

        var resolved = BookingFieldRules.Resolve(fields, values, BookingFieldGiver.Staff, "desk");

        // The user's field 4 is skipped; positions count all fields, so answers of both sides sort together.
        Assert.Equal([(1, "4711"), (3, "false"), (5, "[\"Body\",\"Lens\"]")], resolved.Select(v => (v.FieldId!.Value, v.Value)));
        Assert.Equal([1, 3, 5], resolved.Select(v => v.Position));
        Assert.Equal([4, 5], BookingFieldRules.Resolve(fields, values, BookingFieldGiver.User, "jdoe").Select(v => v.Position));
        Assert.Equal(["Body", "Lens", "Charger"], resolved[2].Items);
        Assert.All(resolved, v => Assert.Equal((BookingFieldGiver.Staff, "desk"), (v.GivenBy, v.GivenById)));
    }

    [Fact]
    public void Apply_changes_only_the_answers_of_one_side()
    {
        var condition = Field(1, "Condition", phase: BookingFieldPhase.Feedback, by: BookingFieldFilledBy.Both);
        var other = Field(2, "Other", phase: BookingFieldPhase.Feedback, by: BookingFieldFilledBy.Both);
        List<BookingFieldValue> stored =
        [
            new() { FieldId = 1, Value = "Lens was dirty", Phase = BookingFieldPhase.Feedback, GivenBy = BookingFieldGiver.User },
            new() { FieldId = 2, Value = "old", Phase = BookingFieldPhase.Feedback, GivenBy = BookingFieldGiver.Staff },
            new() { FieldId = null, Label = "Deleted", Value = "kept", Phase = BookingFieldPhase.Feedback, GivenBy = BookingFieldGiver.Staff },
        ];

        var answers = BookingFieldRules.Resolve([condition, other], new Dictionary<string, string?> { ["field:1"] = "Lens cleaned" }, BookingFieldGiver.Staff, "desk");
        BookingFieldRules.Apply(stored, [condition, other], answers, BookingFieldPhase.Feedback, BookingFieldGiver.Staff);

        Assert.Equal([(1, BookingFieldGiver.User, "Lens was dirty"), (null, BookingFieldGiver.Staff, "kept"), (1, BookingFieldGiver.Staff, "Lens cleaned")],
            stored.Select(v => (v.FieldId, v.GivenBy, v.Value)));

        var again = BookingFieldRules.Resolve([condition], new Dictionary<string, string?> { ["field:1"] = "Checked" }, BookingFieldGiver.Staff, "desk");
        BookingFieldRules.Apply(stored, [condition], again, BookingFieldPhase.Feedback, BookingFieldGiver.Staff);
        Assert.Equal("Checked", stored.Single(v => v.FieldId == 1 && v.GivenBy == BookingFieldGiver.Staff).Value);
        Assert.Equal(new Dictionary<string, string?> { ["field:1"] = "Checked" },
            BookingFieldRules.Inputs(stored, [condition, other], BookingFieldPhase.Feedback, BookingFieldGiver.Staff));
    }

    [Fact]
    public void Rows_name_both_sides_and_list_missing_items()
    {
        List<BookingFieldValue> values =
        [
            new() { FieldId = 1, Position = 1, Label = "Condition", Type = BookingAttributeType.Text, Value = "Lens cleaned", FilledBy = BookingFieldFilledBy.Both, GivenBy = BookingFieldGiver.Staff, GivenById = "d" },
            new() { FieldId = 1, Position = 1, Label = "Condition", Type = BookingAttributeType.Text, Value = "Lens was dirty", FilledBy = BookingFieldFilledBy.Both, GivenBy = BookingFieldGiver.User, GivenById = "j" },
            new() { FieldId = 2, Position = 2, Label = "Parts returned", Type = BookingAttributeType.Checklist, Value = "[\"Body\",\"Lens\"]", Items = ["Body", "Lens", "Charger"], FilledBy = BookingFieldFilledBy.Staff, GivenBy = BookingFieldGiver.Staff },
            new() { FieldId = null, Position = 3, Label = "Complete", Type = BookingAttributeType.Checkbox, Value = "true", GivenBy = BookingFieldGiver.Staff },
            new() { FieldId = null, Position = 4, Label = "Empty", Type = BookingAttributeType.Checklist, Value = "[]", Items = ["A"], GivenBy = BookingFieldGiver.Staff, FilledBy = BookingFieldFilledBy.Both, GivenById = "gone" },
            new() { FieldId = 5, Position = 5, Label = "Shared", Type = BookingAttributeType.Text, Value = "ok", FilledBy = BookingFieldFilledBy.Either, GivenBy = BookingFieldGiver.User, GivenById = "j" },
        ];
        var names = new Dictionary<string, string> { ["d"] = "desk", ["j"] = "jdoe" };

        var rows = BookingFieldRules.Rows(values, id => id is not null && names.TryGetValue(id, out var n) ? n : "deleted user", L);

        Assert.Equal(["Condition: jdoe: Lens was dirty; desk: Lens cleaned", "Parts returned: Body, Lens", "Complete: yes", "Empty: deleted user: none", "Shared: jdoe: ok"],
            rows.Select(r => $"{r.Label}: {string.Join("; ", r.Answers)}"));
        Assert.Equal(["Charger"], rows[1].Answers.Single().Missing);
        Assert.Equal(["Condition: Lens was dirty", "Condition: Lens cleaned", "Parts returned: Body, Lens", "Complete: yes", "Empty: none", "Shared: ok"],
            BookingFieldRules.Lines(values, L));
        Assert.Empty(BookingFieldRules.Missing(values[0]));
    }

    [Fact]
    public void Sync_keeps_ids_adds_new_and_removes_others()
    {
        List<BookingFieldAssignment> stored = [new() { Id = 5, FieldId = 1, Position = 1 }, new() { Id = 6, FieldId = 2, Position = 2 }];
        var created = new BookingField { Name = "New", Label = "New" };
        var removed = BookingFieldSync.Apply(
            [new() { FieldId = 1, Position = 2, Required = true }, new() { Field = created, Position = 1 }, new() { FieldId = 3, Position = 3 }], stored);

        Assert.Equal([6], removed.Select(a => a.Id));
        Assert.Equal([(5, 1, 2, true), (0, 0, 1, false), (0, 3, 3, false)], stored.Select(a => (a.Id, a.FieldId, a.Position, a.Required)));
        Assert.Same(created, stored[1].Field);
    }

    [Fact]
    public void Checklist_items_of_empty_and_invalid_values()
    {
        Assert.Empty(BookingAttributeRules.ChecklistItems(null)!);
        Assert.Empty(BookingAttributeRules.ChecklistItems(" ")!);
        Assert.Null(BookingAttributeRules.ChecklistItems("no json"));
        Assert.Equal(["Body"], BookingAttributeRules.ChecklistItems("[\"Body\"]"));
    }
}
