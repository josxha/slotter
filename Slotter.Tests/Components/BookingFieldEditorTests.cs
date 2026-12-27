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

    [Fact]
    public async Task Resource_fields_are_added_reordered_removed_and_saved()
    {
        var id = await ResourceAsync("Camera");
        var page = RenderPage<ResourceEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='booking-fields']");

        await ClickAsync(page, "Add field");
        await FillAsync(page, "Label", "Parts", 0);
        await SelectAsync(page, "Asked", "As feedback", 0);
        await SelectAsync(page, "Type", "Checklist", 0);
        await FillAsync(page, "Items", "Body\nLens", 0);
        await SelectAsync(page, "Given by", "Staff", 0);

        await ClickAsync(page, "Add field");
        await FillAsync(page, "Label", "Purpose", 1);
        await ClickAsync(page, "Add field");
        await FillAsync(page, "Label", "Removed", 2);
        await ClickNthAsync(page, "Move up", 1);
        await ClickNthAsync(page, "Delete", 2);
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        var fields = await DbAsync(db => db.BookingFields.Where(f => f.ResourceId == id).OrderBy(f => f.Position).ToListAsync());
        Assert.Equal(["Purpose", "Parts"], fields.Select(f => f.Label));
        Assert.Equal((BookingAttributeType.Checklist, BookingFieldPhase.Feedback, BookingFieldFilledBy.Staff),
            (fields[1].Type, fields[1].Phase, fields[1].FilledBy));
        Assert.Equal(["Body", "Lens"], fields[1].Choices);
    }

    [Fact]
    public async Task Feedback_field_for_either_side_is_saved()
    {
        var id = await ResourceAsync("Camera");
        var page = RenderPage<ResourceEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='booking-fields']");

        await ClickAsync(page, "Add field");
        await FillAsync(page, "Label", "Condition", 0);
        await SelectAsync(page, "Asked", "As feedback", 0);
        await SelectAsync(page, "Given by", "Either", 0);
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resources", Navigation.Uri));
        Assert.Equal(BookingFieldFilledBy.Either, await DbAsync(db => db.BookingFields.Where(f => f.ResourceId == id).Select(f => f.FilledBy).SingleAsync()));
    }

    [Fact]
    public async Task Checklist_turns_into_text_when_asked_when_booking_and_empty_label_is_rejected()
    {
        await LabAsync();
        var page = RenderPage<ResourceGroupEdit>();
        page.WaitForElement("[data-testid='booking-fields']");
        await FillAsync(page, "Name", "Cameras");

        await ClickAsync(page, "Add field");
        await SelectAsync(page, "Asked", "As feedback");
        await SelectAsync(page, "Type", "Checklist");
        await SelectAsync(page, "Asked", "When booking");
        page.WaitForAssertion(() => Assert.DoesNotContain(page.FindAll("label"), l => l.TextContent.Trim() == "Items"));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Enter a label.", page.Markup));
        await FillAsync(page, "Label", "Purpose");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.DoesNotContain("/resource-groups/new", Navigation.Uri));
        var field = await DbAsync(db => db.BookingFields.SingleAsync(f => f.ResourceGroupId != null));
        Assert.Equal(("Purpose", BookingAttributeType.Text, BookingFieldPhase.Booking), (field.Label, field.Type, field.Phase));
    }

    [Fact]
    public async Task Completion_dialog_requires_staff_fields_and_user_saves_feedback()
    {
        var ben = await App.CreateUserAsync("ben", Permissions.BookResources);
        var camera = await ResourceAsync("Camera", r => r.BookingFields =
        [
            new BookingField { Label = "Defects", Type = BookingAttributeType.Text, Required = true, Phase = BookingFieldPhase.Feedback, FilledBy = BookingFieldFilledBy.Staff },
            new BookingField { Label = "Condition", Type = BookingAttributeType.Text, Phase = BookingFieldPhase.Feedback, FilledBy = BookingFieldFilledBy.User },
        ]);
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
