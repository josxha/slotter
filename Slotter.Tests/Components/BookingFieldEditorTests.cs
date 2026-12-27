using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookables;
using Slotter.Components.Pages.Bookings;
using Slotter.Data;

namespace Slotter.Tests.Components;

/// <summary>Booking fields in the resource and group forms and the completion dialog on the booking page.</summary>
public sealed class BookingFieldEditorTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
    }

    private static Task ClickNthAsync<T>(IRenderedComponent<T> page, string label, int index) where T : Microsoft.AspNetCore.Components.IComponent =>
        page.InvokeAsync(() => page.FindAll($"button[aria-label='{label}']")[index].ClickAsync(new MouseEventArgs()));

    private static Task CheckAsync<T>(IRenderedComponent<T> page, string testId) where T : Microsoft.AspNetCore.Components.IComponent =>
        page.InvokeAsync(() => page.Find($"input[data-testid='{testId}']").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true }));

    private Task<List<BookingFieldAssignment>> AssignmentsAsync(Func<BookingFieldAssignment, bool> owner) =>
        DbAsync(async db => (await db.BookingFieldAssignments.Include(a => a.Field).ToListAsync()).Where(owner).OrderBy(a => a.Position).ToList());

    [Fact]
    public async Task New_fields_are_created_reordered_removed_and_assigned_to_a_resource()
    {
        var id = await ResourceAsync("Camera");
        var page = RenderPage<ResourceEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='booking-fields']");

        await ClickAsync(page, "New booking field");
        await FillAsync(page, "Internal name", "Parts", 0);
        await FillAsync(page, "Label", "Parts", 0);
        await SelectAsync(page, "Asked", "As feedback", 0);
        await SelectAsync(page, "Type", "Checklist", 0);
        await FillAsync(page, "Items", "Body\nLens", 0);
        await SelectAsync(page, "Given by", "Staff", 0);

        await ClickAsync(page, "New booking field");
        await FillAsync(page, "Internal name", "Purpose", 1);
        await FillAsync(page, "Label", "Purpose", 1);
        await CheckAsync(page, "new-booking-field-required");
        await ClickAsync(page, "New booking field");
        await FillAsync(page, "Internal name", "Removed", 2);
        await FillAsync(page, "Label", "Removed", 2);
        await ClickNthAsync(page, "Move up", 1);
        await ClickNthAsync(page, "Delete", 2);
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        var assigned = await AssignmentsAsync(a => a.ResourceId == id);
        Assert.Equal([("Purpose", true), ("Parts", false)], assigned.Select(a => (a.Field!.Label, a.Required)));
        Assert.Equal((BookingAttributeType.Checklist, BookingFieldPhase.Feedback, BookingFieldFilledBy.Staff),
            (assigned[1].Field!.Type, assigned[1].Field!.Phase, assigned[1].Field!.FilledBy));
        Assert.Equal(["Body", "Lens"], assigned[1].Field!.Choices);
        Assert.Equal(2, await DbAsync(db => db.BookingFields.CountAsync()));
    }

    [Fact]
    public async Task Field_of_the_list_is_assigned_as_required_to_a_group()
    {
        var saved = await WithAsync<BookingFieldService, ResourceResult>(s => s.SaveAsync(User, new BookingField { Name = "Cost centre", Label = "Cost centre", Type = BookingAttributeType.Text }));
        Assert.True(saved.Succeeded);
        await LabAsync();
        var page = RenderPage<ResourceGroupEdit>();
        page.WaitForElement("[data-testid='booking-fields']");
        await FillAsync(page, "Name", "Cameras");

        await ClickAsync(page, "Add field");
        await SelectAsync(page, "Field", "Cost centre (Text, When booking)");
        await CheckAsync(page, "booking-field-required");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.DoesNotContain("/resource-groups/new", Navigation.Uri));
        var assigned = Assert.Single(await AssignmentsAsync(a => a.ResourceGroupId != null));
        Assert.Equal((saved.Id!.Value, true), (assigned.FieldId, assigned.Required));
    }

    [Fact]
    public async Task Unchosen_field_is_rejected()
    {
        await WithAsync<BookingFieldService, ResourceResult>(s => s.SaveAsync(User, new BookingField { Name = "Cost centre", Label = "Cost centre", Type = BookingAttributeType.Text }));
        var page = RenderPage<ResourceGroupEdit>();
        page.WaitForElement("[data-testid='booking-fields']");
        await FillAsync(page, "Name", "Cameras");

        await ClickAsync(page, "Add field");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Choose a field.", page.Markup));
    }

    [Fact]
    public async Task Checklist_turns_into_text_when_asked_when_booking_and_empty_label_is_rejected()
    {
        await LabAsync();
        var page = RenderPage<ResourceGroupEdit>();
        page.WaitForElement("[data-testid='booking-fields']");
        await FillAsync(page, "Name", "Cameras");

        await ClickAsync(page, "New booking field");
        await SelectAsync(page, "Asked", "As feedback");
        await SelectAsync(page, "Type", "Checklist");
        await SelectAsync(page, "Asked", "When booking");
        page.WaitForAssertion(() => Assert.DoesNotContain(page.FindAll("label"), l => l.TextContent.Trim() == "Items"));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Enter a label.", page.Markup));
        Assert.Contains("Enter a name.", page.Markup);
        // The name of a new field follows its label.
        await FillAsync(page, "Label", "Purpose");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.DoesNotContain("/resource-groups/new", Navigation.Uri));
        var field = await DbAsync(db => db.BookingFields.SingleAsync());
        Assert.Equal(("Purpose", "Purpose", BookingAttributeType.Text, BookingFieldPhase.Booking), (field.Name, field.Label, field.Type, field.Phase));
    }

    [Fact]
    public async Task Completion_dialog_requires_staff_fields_and_user_saves_feedback()
    {
        var ben = await App.CreateUserAsync("ben", Permissions.BookResources);
        var camera = await ResourceAsync("Camera", r => r.FieldAssignments = TestFields.Assign(
        [
            new BookingField { Name = "Defects", Label = "Defects", Type = BookingAttributeType.Text, Required = true, Phase = BookingFieldPhase.Feedback, FilledBy = BookingFieldFilledBy.Staff },
            new BookingField { Name = "Condition", Label = "Condition", Type = BookingAttributeType.Text, Phase = BookingFieldPhase.Feedback, FilledBy = BookingFieldFilledBy.User },
        ]));
        var id = await BookAsync(ben, camera, Monday.AddHours(13), Monday.AddHours(14));
        Clock.SetLocal(Monday.AddHours(15));

        await ActAsAsync(ben);
        var page = RenderPage<BookingDetailsPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='feedback-form']");
        await FillAsync(page, "Condition", "Fine");
        await ClickAsync(page, "Save feedback");
        page.WaitForAssertion(() => Assert.Contains("Feedback saved.", StatusMessages()));
        Assert.Equal("Fine", (await DbAsync(db => db.BookingFieldValues.SingleAsync(v => v.BookingId == id))).Value);

        var admin = await DbAsync(db => db.Users.SingleAsync(u => u.UserName == "admin"));
        await ActAsAsync(admin);
        page = RenderPage<BookingDetailsPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='complete']");
        var open = ClickAsync(page, "Complete");
        var dialogs = Dialogs!;
        dialogs.WaitForElement("[data-testid='complete-dialog']");
        dialogs.WaitForAssertion(() => Assert.Contains("<strong>Condition:</strong> Fine", dialogs.Markup));
        await ClickAsync(dialogs, "Complete");
        dialogs.WaitForAssertion(() => Assert.Contains("This field is required.", dialogs.Markup));

        await FillAsync(dialogs, "Defects", "None");
        await ClickAsync(dialogs, "Complete");
        await open;

        Assert.Contains("Booking completed.", StatusMessages());
        Assert.True(await DbAsync(db => db.Bookings.AnyAsync(b => b.Id == id && b.CompletedAt != null)));
    }
}
