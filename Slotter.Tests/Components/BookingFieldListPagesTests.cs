using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookables;

namespace Slotter.Tests.Components;

/// <summary>The central list of booking fields and its form (booking-fields).</summary>
public sealed class BookingFieldListPagesTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
    }

    private async Task<int> FieldAsync(string label)
    {
        var result = await WithAsync<BookingFieldService, ResourceResult>(s =>
            s.SaveAsync(User, new BookingField { Name = label, Label = label, Type = BookingAttributeType.Select, Choices = ["Team", "Cost centre"] }));
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    private async Task GroupAsync(string name, int field)
    {
        var result = await WithAsync<ResourceGroupService, ResourceResult>(s =>
            s.SaveAsync(User, new ResourceGroup { Name = name, FieldAssignments = [new() { FieldId = field }] }));
        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task List_shows_type_phase_and_users()
    {
        var empty = RenderPage<BookingFieldList>();
        empty.WaitForAssertion(() => Assert.Contains("No booking fields yet.", empty.Markup));
        var paidBy = await FieldAsync("Paid by");
        await FieldAsync("Notes");
        await GroupAsync("Laser cutters", paidBy);

        var page = RenderPage<BookingFieldList>();
        page.WaitForElement("tbody tr");

        var rows = page.FindAll("tbody tr");
        Assert.Equal(["Notes", "Paid by"], rows.Select(r => r.QuerySelector("a")!.TextContent.Trim()));
        Assert.Contains("Selection", rows[1].TextContent);
        Assert.Contains("When booking", rows[1].TextContent);
        Assert.Contains("Laser cutters", rows[1].QuerySelector("[data-testid='used-by']")!.TextContent);
        Assert.Equal("—", rows[0].QuerySelector("[data-testid='used-by']")!.TextContent.Trim());
    }

    [Fact]
    public async Task Field_in_use_is_not_deleted_and_unused_field_is()
    {
        var paidBy = await FieldAsync("Paid by");
        await GroupAsync("Laser cutters", paidBy);
        var page = RenderPage<BookingFieldList>();
        page.WaitForElement("tbody tr");

        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;
        page.WaitForAssertion(() => Assert.Contains(StatusMessages(), m => m.Contains("Laser cutters")));
        Assert.Equal(1, await DbAsync(db => db.BookingFields.CountAsync()));

        await FieldAsync("Notes");
        var list = RenderPage<BookingFieldList>();
        list.WaitForAssertion(() => Assert.Equal(2, list.FindAll("tbody tr").Count));
        var deleteNotes = list.InvokeAsync(() => list.FindAll("button[aria-label='Delete']")[0].Click());
        await AnswerDialogAsync("Delete");
        await deleteNotes;
        list.WaitForAssertion(() => Assert.Single(list.FindAll("tbody tr")));
    }

    [Fact]
    public async Task New_field_is_saved_and_edit_shows_its_users()
    {
        var page = RenderPage<BookingFieldEdit>();
        page.WaitForElement("input");
        await FillAsync(page, "Internal name", "Purpose");
        await FillAsync(page, "Label", "Purpose");
        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.EndsWith("/booking-fields", Navigation.Uri));
        var field = await DbAsync(db => db.BookingFields.SingleAsync());
        Assert.Equal(("Purpose", BookingAttributeType.Text), (field.Label, field.Type));

        await GroupAsync("Laser cutters", field.Id);
        var edit = RenderPage<BookingFieldEdit>(p => p.Add(x => x.Id, field.Id));
        edit.WaitForElement("[data-testid='used-by']");
        Assert.Contains("Laser cutters", edit.Find("[data-testid='used-by']").TextContent);
        await FillAsync(edit, "Label", "Purpose of use");
        await ClickAsync(edit, "Save");
        await EventuallyAsync(async () => (await DbAsync(db => db.BookingFields.SingleAsync())).Label == "Purpose of use");
    }

    [Fact]
    public async Task Copy_starts_a_new_field_and_unknown_field_shows_not_found()
    {
        var paidBy = await FieldAsync("Paid by");
        Navigation.NavigateTo($"booking-fields/new?copy={paidBy}");
        var copy = RenderPage<BookingFieldEdit>();
        copy.WaitForElement("input");
        await ClickAsync(copy, "Save");
        await EventuallyAsync(async () => await DbAsync(db => db.BookingFields.CountAsync()) == 2);
        var fields = await DbAsync(db => db.BookingFields.OrderBy(f => f.Id).Select(f => new { f.Name, f.Label }).ToListAsync());
        Assert.Equal([("Paid by", "Paid by"), ("Paid by (copy)", "Paid by")], fields.Select(f => (f.Name, f.Label)));

        var missing = RenderPage<BookingFieldEdit>(p => p.Add(x => x.Id, 999));
        missing.WaitForAssertion(() => Assert.Contains("Booking field not found.", missing.Markup));
    }
}
