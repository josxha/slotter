using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;

namespace Slotter.Tests.Bookings;

/// <summary>Booking fields asked when booking, feedback and completion through <see cref="BookingService"/>. "desk" holds "complete bookings".</summary>
public sealed class BookingServiceFieldTests : BookingTestBase
{
    private ApplicationUser _desk = null!;

    private async Task InitWithDeskAsync()
    {
        await InitAsync();
        _desk = await F.CreateUserAsync("desk");
        var role = (await F.Roles(Scope).SaveAsync(Admin, null, "Desk", [Permissions.CompleteBookings])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, role, _desk.Id)).Succeeded);
    }

    private static BookingField Text(string label, BookingFieldPhase phase = BookingFieldPhase.Booking,
        BookingFieldFilledBy by = BookingFieldFilledBy.User, bool required = false) =>
        new() { Name = label, Label = label, Type = BookingAttributeType.Text, Phase = phase, FilledBy = by, Required = required };

    private async Task<(int Id, Dictionary<string, int> Fields)> ResourceWithAsync(string name, params BookingField[] fields)
    {
        var id = await CreateResourceAsync(name, r => r.FieldAssignments = [.. fields.Select(BookingFieldAssignment.New)]);
        var stored = (await Resources.GetAsync(id))!.FieldAssignments;
        return (id, stored.ToDictionary(a => a.Field!.Label, a => a.FieldId));
    }

    /// <summary>Removes the field from <paramref name="resource"/> and deletes it from the list.</summary>
    private async Task DeleteFieldAsync(int resource, string label)
    {
        var stored = (await Resources.GetAsync(resource))!;
        var field = stored.FieldAssignments.Single(a => a.Field!.Label == label).FieldId;
        stored.FieldAssignments.RemoveAll(a => a.FieldId == field);
        Assert.True((await Resources.SaveAsync(Admin, stored)).Succeeded);
        Assert.True((await Scope.ServiceProvider.GetRequiredService<BookingFieldService>().DeleteAsync(Admin, field)).Succeeded);
    }

    private static Dictionary<string, string?> Values(Dictionary<string, int> fields, params (string Label, string? Value)[] values) =>
        values.ToDictionary(v => "field:" + fields[v.Label], v => v.Value);

    /// <summary>A booking of <paramref name="resource"/> for jdoe on Monday 13:00–14:00; the clock then moves to 15:00.</summary>
    private async Task<int> EndedBookingAsync(int resource, ApplicationUser? user = null)
    {
        user ??= Jdoe;
        var id = await BookAsync(user, At(Monday, "13:00"), At(Monday, "14:00"), resource);
        F.Time.SetLocal(At(Monday, "15:00"));
        return id;
    }

    [Fact]
    public async Task Value_saved_when_booking_kept_after_the_field_is_removed_and_shown_in_email()
    {
        await InitWithDeskAsync();
        var (laser, fields) = await ResourceWithAsync("Laser cutter", Text("Cost centre"));

        var id = await BookAsync(Jdoe, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser) with
        {
            Fields = Values(fields, ("Cost centre", "4711")),
        });
        Assert.Contains("Cost centre: 4711", F.Emails.Sent.Last().TextBody);

        await DeleteFieldAsync(laser, "Cost centre");

        var details = (await Bookings.GetAsync(Admin, id))!;
        var value = Assert.Single(details.Booking.FieldValues);
        Assert.Equal(((int?)null, "Cost centre", "4711"), (value.FieldId, value.Label, value.Value));

        // A change keeps the answer to the removed field.
        Assert.True((await ChangeAsync(Assistant, id, Request(Jdoe, At(Monday, "13:00"), At(Monday, "15:00"), laser))).Succeeded);
        Assert.Equal("4711", Assert.Single((await Bookings.GetAsync(Admin, id))!.Booking.FieldValues).Value);
    }

    [Fact]
    public async Task Required_field_missing_rejected_at_the_field()
    {
        await InitWithDeskAsync();
        var (laser, fields) = await ResourceWithAsync("Laser cutter", Text("Cost centre", required: true));

        var result = await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser));

        Assert.Equal([(BookingProblemCode.AttributeRequired, BookingFields.Attribute("field:" + fields["Cost centre"]))],
            result.Problems.Select(p => (p.Code, p.Field)));
    }

    [Fact]
    public async Task Change_by_staff_records_old_and_new_value_and_drops_answers_of_other_resources()
    {
        await InitWithDeskAsync();
        var (laser, fields) = await ResourceWithAsync("Laser cutter", Text("Cost centre"));
        var (printer, printerFields) = await ResourceWithAsync("Prusa MK4", Text("Material colour"));
        var id = await BookAsync(Jdoe, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser) with
        {
            Fields = Values(fields, ("Cost centre", "4711")),
        });

        var result = await ChangeAsync(Assistant, id, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser) with
        {
            Fields = Values(fields, ("Cost centre", "4712")),
        });

        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        var entry = (await Bookings.GetAsync(Admin, id))!.History[0];
        var change = Assert.Single(entry.Fields);
        Assert.Equal((BookingFields.Attributes, "Cost centre: 4711", "Cost centre: 4712"), (change.Field, change.Before.Single(), change.After.Single()));

        Assert.True((await ChangeAsync(Assistant, id, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer) with
        {
            Fields = Values(printerFields, ("Material colour", "Red")),
        })).Succeeded);
        Assert.Equal(["Material colour"], (await Bookings.GetAsync(Admin, id))!.Booking.FieldValues.Select(v => v.Label));
    }

    [Fact]
    public async Task Completion_with_checklist_records_history_and_event()
    {
        await InitWithDeskAsync();
        var parts = new BookingField
        {
            Name = "Parts returned", Label = "Parts returned", Type = BookingAttributeType.Checklist, Choices = ["Body", "Lens", "Charger"], Phase = BookingFieldPhase.Feedback,
            FilledBy = BookingFieldFilledBy.Staff,
        };
        var (camera, fields) = await ResourceWithAsync("Camera", parts, Text("Defects", BookingFieldPhase.Feedback, BookingFieldFilledBy.Staff));
        var id = await EndedBookingAsync(camera);

        var before = (await Bookings.GetAsync(P(_desk), id))!;
        Assert.True(before.Completion.CanComplete);
        Assert.False(before.Completion.CanGiveFeedback);
        Assert.Equal(["Parts returned", "Defects"], before.Completion.StaffFields.Select(f => f.Label));

        var result = await Bookings.CompleteAsync(P(_desk), id, Values(fields, ("Parts returned", "[\"Lens\",\"Body\"]"), ("Defects", "Scratch on lens")));

        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        var details = (await Bookings.GetAsync(Admin, id))!;
        Assert.Equal((true, "desk"), (details.Booking.IsCompleted, details.Completion.CompletedBy?.UserName));
        Assert.False(details.Completion.CanComplete);
        var entry = details.History[0];
        Assert.Equal((BookingChangeKind.Completed, "desk"), (entry.Kind, entry.Actor?.UserName));
        Assert.Equal(["Parts returned: Body, Lens", "Defects: Scratch on lens"], entry.Fields.Single().After);
        Assert.Contains(await F.EventsAsync(), e => e.Type == EventTypes.Bookings.Completed && e.SubjectId == id.ToString());

        Assert.Equal(BookingProblemCode.AlreadyCompleted, (await Bookings.CompleteAsync(P(_desk), id, null)).Problems.Single().Code);
    }

    [Fact]
    public async Task Completion_rejected_before_end_when_cancelled_without_permission_and_without_required_answer()
    {
        await InitWithDeskAsync();
        var (camera, fields) = await ResourceWithAsync("Camera", Text("Defects", BookingFieldPhase.Feedback, BookingFieldFilledBy.Staff, required: true));
        var running = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), camera);
        var cancelled = await BookAsync(Jdoe, At(Monday, "15:00"), At(Monday, "16:00"), camera);
        Assert.True((await Bookings.CancelAsync(Admin, cancelled)).Succeeded);

        Assert.Equal(BookingProblemCode.NotEnded, (await Bookings.CompleteAsync(P(_desk), running, null)).Problems.Single().Code);
        F.Time.SetLocal(At(Monday, "17:00"));
        Assert.Equal(BookingProblemCode.Cancelled, (await Bookings.CompleteAsync(P(_desk), cancelled, null)).Problems.Single().Code);
        Assert.Equal(BookingProblemCode.BookingNotFound, (await Bookings.CompleteAsync(P(Anna), running, null)).Problems.Single().Code);
        Assert.Equal(BookingProblemCode.NotAllowed, (await Bookings.CompleteAsync(P(Jdoe), running, null)).Problems.Single().Code);
        Assert.Null(await Bookings.GetAsync(P(Anna), running));
        Assert.False((await Bookings.GetAsync(P(Jdoe), running))!.Completion.CanComplete);

        var missing = await Bookings.CompleteAsync(P(_desk), running, null);
        Assert.Equal([(BookingProblemCode.AttributeRequired, BookingFields.Attribute("field:" + fields["Defects"]))], missing.Problems.Select(p => (p.Code, p.Field)));
        Assert.False((await LoadAsync(running))!.IsCompleted);
    }

    [Fact]
    public async Task User_feedback_and_staff_answers_stay_separate()
    {
        await InitWithDeskAsync();
        var (laser, fields) = await ResourceWithAsync("Laser cutter", Text("Condition", BookingFieldPhase.Feedback, BookingFieldFilledBy.Both),
            Text("Feedback", BookingFieldPhase.Feedback, BookingFieldFilledBy.User, required: true));
        var id = await EndedBookingAsync(laser);

        var mine = (await Bookings.GetAsync(P(Jdoe), id))!;
        Assert.True(mine.Completion.CanGiveFeedback);
        Assert.Equal(["Condition", "Feedback"], mine.Completion.UserFields.Select(f => f.Label));
        Assert.Equal(BookingProblemCode.AttributeRequired, (await Bookings.GiveFeedbackAsync(P(Jdoe), id, null)).Problems.Single().Code);
        Assert.Equal(BookingProblemCode.NotAllowed, (await Bookings.GiveFeedbackAsync(P(_desk), id, null)).Problems.Single().Code);

        Assert.True((await Bookings.GiveFeedbackAsync(P(Jdoe), id, Values(fields, ("Condition", "Lens was dirty"), ("Feedback", "Fine")))).Succeeded);
        // Saving the same answers adds no history entry.
        Assert.True((await Bookings.GiveFeedbackAsync(P(Jdoe), id, Values(fields, ("Condition", "Lens was dirty"), ("Feedback", "Fine")))).Succeeded);
        Assert.True((await Bookings.CompleteAsync(P(_desk), id, Values(fields, ("Condition", "Lens cleaned")))).Succeeded);

        var details = (await Bookings.GetAsync(Admin, id))!;
        var rows = details.Completion.Rows(details.Booking, BookingFieldPhase.Feedback, Scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<Slotter.Resources.AppStrings>>(), "deleted user");
        Assert.Equal(["Condition: John Doe (jdoe): Lens was dirty; desk: Lens cleaned", "Feedback: Fine"],
            rows.Select(r => $"{r.Label}: {string.Join("; ", r.Answers)}"));
        Assert.Equal([BookingChangeKind.Completed, BookingChangeKind.Feedback, BookingChangeKind.Created], details.History.Select(h => h.Kind));
        Assert.Equal(BookingProblemCode.AlreadyCompleted, (await Bookings.GiveFeedbackAsync(P(Jdoe), id, null)).Problems.Single().Code);
    }

    [Fact]
    public async Task Shared_answer_given_by_the_user_or_staff()
    {
        await InitWithDeskAsync();
        var (laser, fields) = await ResourceWithAsync("Laser cutter",
            Text("Condition", BookingFieldPhase.Feedback, BookingFieldFilledBy.Either, required: true),
            Text("Note", BookingFieldPhase.Feedback, BookingFieldFilledBy.Either));
        var id = await EndedBookingAsync(laser);
        var localizer = Scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<Slotter.Resources.AppStrings>>();
        async Task<List<string>> RowsAsync()
        {
            var details = (await Bookings.GetAsync(Admin, id))!;
            return details.Completion.Rows(details.Booking, BookingFieldPhase.Feedback, localizer, "deleted user")
                .Select(r => $"{r.Label}: {string.Join("; ", r.Answers)}").ToList();
        }

        var mine = (await Bookings.GetAsync(P(Jdoe), id))!;
        Assert.Equal(["Condition", "Note"], mine.Completion.UserFields.Select(f => f.Label));
        Assert.Equal(["Condition", "Note"], mine.Completion.StaffFields.Select(f => f.Label));

        // The user may leave the required field to staff; staff must not.
        Assert.True((await Bookings.GiveFeedbackAsync(P(Jdoe), id, Values(fields, ("Note", "Loud")))).Succeeded);
        Assert.Equal([(BookingProblemCode.AttributeRequired, BookingFields.Attribute("field:" + fields["Condition"]))],
            (await Bookings.CompleteAsync(P(_desk), id, Values(fields, ("Note", "Loud")))).Problems.Select(p => (p.Code, p.Field)));
        Assert.True((await Bookings.GiveFeedbackAsync(P(Jdoe), id, Values(fields, ("Condition", "Lens was dirty"), ("Note", "Loud")))).Succeeded);
        Assert.Equal(["Condition: John Doe (jdoe): Lens was dirty", "Note: John Doe (jdoe): Loud"], await RowsAsync());

        // Staff keep "Note" and change "Condition"; each answer names who gave it.
        Assert.True((await Bookings.CompleteAsync(P(_desk), id, Values(fields, ("Condition", "Lens cleaned"), ("Note", "Loud")))).Succeeded);
        Assert.Equal(["Condition: desk: Lens cleaned", "Note: John Doe (jdoe): Loud"], await RowsAsync());

        var details = (await Bookings.GetAsync(Admin, id))!;
        Assert.Equal(2, details.Booking.FieldValues.Count);
        Assert.Equal([BookingChangeKind.Completed, BookingChangeKind.Feedback, BookingChangeKind.Feedback, BookingChangeKind.Created],
            details.History.Select(h => h.Kind));
        // The completion lists only what staff gave or changed; the kept "Note" stays with the user's feedback.
        Assert.Equal(["Condition: Lens cleaned"], details.History[0].Fields.Single().After);
        Assert.Equal(["Condition: Lens was dirty", "Note: Loud"], details.History[1].Fields.Single().After);
        Assert.Equal(BookingProblemCode.AlreadyCompleted, (await Bookings.GiveFeedbackAsync(P(Jdoe), id, null)).Problems.Single().Code);
    }

    [Fact]
    public async Task Shared_answer_changed_by_the_user_while_staff_complete_stays()
    {
        await InitWithDeskAsync();
        var (laser, fields) = await ResourceWithAsync("Laser cutter", Text("Condition", BookingFieldPhase.Feedback, BookingFieldFilledBy.Either));
        var id = await EndedBookingAsync(laser);
        Assert.True((await Bookings.GiveFeedbackAsync(P(Jdoe), id, Values(fields, ("Condition", "old")))).Succeeded);
        var shown = (await Bookings.GetAsync(P(_desk), id))!;
        var values = shown.Completion.Inputs(shown.Booking, BookingFieldGiver.Staff);
        Assert.Equal("old", Assert.Single(values).Value);

        Assert.True((await Bookings.GiveFeedbackAsync(P(Jdoe), id, Values(fields, ("Condition", "new")))).Succeeded);
        Assert.True((await Bookings.CompleteAsync(P(_desk), id, values, values)).Succeeded);

        var details = (await Bookings.GetAsync(Admin, id))!;
        var value = Assert.Single(details.Booking.FieldValues);
        Assert.Equal(("new", BookingFieldGiver.User), (value.Value, value.GivenBy));
        Assert.Empty(details.History[0].Fields);
    }

    [Fact]
    public async Task Feedback_rows_follow_the_field_order_across_both_sides()
    {
        await InitWithDeskAsync();
        var (laser, fields) = await ResourceWithAsync("Laser cutter", Text("A", BookingFieldPhase.Feedback, BookingFieldFilledBy.User),
            Text("B", BookingFieldPhase.Feedback, BookingFieldFilledBy.User), Text("C", BookingFieldPhase.Feedback, BookingFieldFilledBy.Staff),
            Text("D", BookingFieldPhase.Feedback, BookingFieldFilledBy.Both));
        var id = await EndedBookingAsync(laser);
        Assert.True((await Bookings.GiveFeedbackAsync(P(Jdoe), id, Values(fields, ("A", "a"), ("B", "b"), ("D", "user d")))).Succeeded);
        Assert.True((await Bookings.CompleteAsync(P(_desk), id, Values(fields, ("C", "c"), ("D", "staff d")))).Succeeded);
        var localizer = Scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<Slotter.Resources.AppStrings>>();

        var details = (await Bookings.GetAsync(Admin, id))!;
        Assert.Equal(["A: a", "B: b", "C: c", "D: John Doe (jdoe): user d; desk: staff d"],
            details.Completion.Rows(details.Booking, BookingFieldPhase.Feedback, localizer, "deleted user").Select(r => $"{r.Label}: {string.Join("; ", r.Answers)}"));

        // After the field for both sides is deleted, its two answers still form one row.
        await DeleteFieldAsync(laser, "D");
        details = (await Bookings.GetAsync(Admin, id))!;
        Assert.Equal(["A: a", "B: b", "C: c", "D: John Doe (jdoe): user d; desk: staff d"],
            details.Completion.Rows(details.Booking, BookingFieldPhase.Feedback, localizer, "deleted user").Select(r => $"{r.Label}: {string.Join("; ", r.Answers)}"));
    }

    [Fact]
    public async Task Longest_checklist_with_non_ascii_items_is_stored()
    {
        await InitWithDeskAsync();
        var items = Enumerable.Range(0, BookingField.MaxChecklistItems)
            .Select(i => i.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + new string('ä', BookingField.LabelMaxLength - 2)).ToArray();
        var (camera, fields) = await ResourceWithAsync("Camera", new BookingField
        {
            Name = "Parts", Label = "Parts", Type = BookingAttributeType.Checklist, Choices = [.. items], Phase = BookingFieldPhase.Feedback, FilledBy = BookingFieldFilledBy.Staff,
        });
        var id = await EndedBookingAsync(camera);

        Assert.True((await Bookings.CompleteAsync(P(_desk), id, Values(fields, ("Parts", System.Text.Json.JsonSerializer.Serialize(items))))).Succeeded);

        Assert.Empty(BookingFieldRules.Missing(Assert.Single((await Bookings.GetAsync(Admin, id))!.Booking.FieldValues)));
    }

    [Fact]
    public async Task Event_booking_takes_feedback_of_the_responsible_user()
    {
        await InitWithDeskAsync();
        var (laser, fields) = await ResourceWithAsync("Laser cutter", Text("Condition", BookingFieldPhase.Feedback, BookingFieldFilledBy.Both));
        var events = Scope.ServiceProvider.GetRequiredService<EventService>();
        var saved = await events.SaveAsync(Admin, null, null, new EventInput("Laser cutter introduction", null, At(Monday, "13:00"), At(Monday, "14:00"),
            null, null, Assistant.Id, [new EventResourceInput(laser, EventResourceMode.Use, null)]), null);
        Assert.True(saved.Succeeded);
        F.Time.SetLocal(At(Monday, "15:00"));
        await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        var id = (await db.Bookings.SingleAsync(b => b.EventId == saved.Id)).Id;

        Assert.True((await Bookings.GiveFeedbackAsync(P(Assistant), id, Values(fields, ("Condition", "Fine")))).Succeeded);
        Assert.True((await Bookings.CompleteAsync(P(_desk), id, Values(fields, ("Condition", "Checked")))).Succeeded);

        var values = (await Bookings.GetAsync(Admin, id))!.Booking.FieldValues;
        Assert.Equal([(BookingFieldGiver.User, "Fine"), (BookingFieldGiver.Staff, "Checked")], values.Select(v => (v.GivenBy, v.Value)));
    }

    [Fact]
    public async Task Anonymizing_removes_answers_and_the_completing_user()
    {
        await InitWithDeskAsync();
        var (laser, fields) = await ResourceWithAsync("Laser cutter", Text("Defects", BookingFieldPhase.Feedback, BookingFieldFilledBy.Staff));
        var id = await EndedBookingAsync(laser);
        Assert.True((await Bookings.CompleteAsync(P(_desk), id, Values(fields, ("Defects", "None")))).Succeeded);

        await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            Assert.Equal(1, await BookingAnonymizer.AnonymizeAsync(db, db.Bookings.Where(b => b.Id == id), CancellationToken.None));
            await tx.CommitAsync();
        }

        var booking = await db.Bookings.AsNoTracking().Include(b => b.FieldValues).SingleAsync(b => b.Id == id);
        Assert.Equal(((string?)null, true), (booking.CompletedById, booking.IsCompleted));
        Assert.Empty(booking.FieldValues);
    }

    [Fact]
    public async Task Group_fields_are_saved_and_asked_before_resource_fields()
    {
        await InitWithDeskAsync();
        var groups = Scope.ServiceProvider.GetRequiredService<ResourceGroupService>();
        var saved = await groups.SaveAsync(Admin, new ResourceGroup { Name = "3D printing", DefaultScheduleId = Lab, FieldAssignments = [BookingFieldAssignment.New(Text("Purpose"))] });
        Assert.True(saved.Succeeded);
        var group = (await groups.GetAsync(saved.Id!.Value))!;
        var purposeId = group.FieldAssignments.Single().FieldId;
        group.FieldAssignments.Add(BookingFieldAssignment.New(Text("Project")));
        Assert.True((await groups.SaveAsync(Admin, group)).Succeeded);
        Assert.Equal([(purposeId, "Purpose"), (purposeId + 1, "Project")],
            (await groups.GetAsync(group.Id))!.FieldAssignments.Select(a => (a.FieldId, a.Field!.Label)));

        var printer = await CreateResourceAsync("Prusa MK4", r =>
        {
            r.GroupId = group.Id;
            r.FieldAssignments = [BookingFieldAssignment.New(Text("Material colour"))];
        });

        var resource = (await Resources.GetAsync(printer))!;
        Assert.Equal(["Purpose", "Project", "Material colour"], BookingFieldRules.For(resource, BookingFieldPhase.Booking).Select(f => f.Label));

        var invalid = await groups.SaveAsync(Admin, new ResourceGroup { Name = "Other", DefaultScheduleId = Lab, FieldAssignments = [BookingFieldAssignment.New(Text(" "))] });
        Assert.Equal([(ResourceIssueCodes.FieldNameRequired, "BookingField[0].Name"), (ResourceIssueCodes.FieldLabelRequired, "BookingField[0]")],
            invalid.Errors.Select(e => (e.Code, e.Field)));
    }
}
