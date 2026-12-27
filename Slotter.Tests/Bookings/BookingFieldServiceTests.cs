using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Tests.Bookings;

/// <summary>The central list of booking fields: listing with usage, saving, deleting and the event log.</summary>
public sealed class BookingFieldServiceTests : BookingTestBase
{
    private BookingFieldService Fields => Scope.ServiceProvider.GetRequiredService<BookingFieldService>();

    private ResourceGroupService Groups => Scope.ServiceProvider.GetRequiredService<ResourceGroupService>();

    private static BookingField Select(string label, params string[] choices) =>
        new() { Name = label, Label = label, Type = BookingAttributeType.Select, Choices = [.. choices] };

    private async Task<int> CreateFieldAsync(BookingField field)
    {
        var result = await Fields.SaveAsync(Admin, field);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    private async Task<int> CreateGroupAsync(string name, params BookingFieldAssignment[] assignments)
    {
        var result = await Groups.SaveAsync(Admin, new ResourceGroup { Name = name, DefaultScheduleId = Lab, FieldAssignments = [.. assignments] });
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    private async Task<List<EventLogEntry>> FieldEventsAsync()
    {
        await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await db.EventLogEntries.AsNoTracking().Where(e => e.SubjectType == SubjectTypes.BookingField).OrderBy(e => e.Id).ToListAsync();
    }

    [Fact]
    public async Task List_is_sorted_by_label_and_names_the_groups_and_resources_using_each_field()
    {
        await InitAsync();
        var paidBy = await CreateFieldAsync(Select("Paid by", "Team", "Cost centre"));
        var notes = await CreateFieldAsync(new BookingField { Name = "Notes", Label = "Notes", Type = BookingAttributeType.Text, MaxLength = 200 });
        await CreateGroupAsync("Laser cutters", new BookingFieldAssignment { FieldId = paidBy, Required = true });
        await CreateGroupAsync("3D printers", new BookingFieldAssignment { FieldId = paidBy });
        await CreateResourceAsync("Prusa MK4", r => r.FieldAssignments = [new BookingFieldAssignment { FieldId = paidBy }]);

        var all = await Fields.GetAllAsync();

        Assert.Equal(["Notes", "Paid by"], all.Select(f => f.Label));
        Assert.Empty(all[0].Groups);
        Assert.Empty(all[0].Resources);
        Assert.Equal(["3D printers", "Laser cutters"], all[1].Groups);
        Assert.Equal(["Prusa MK4"], all[1].Resources);
        var (field, summary) = (await Fields.GetAsync(paidBy))!.Value;
        Assert.Equal(["Team", "Cost centre"], field.Choices);
        Assert.Equal(["3D printers", "Laser cutters"], summary.Groups);
        Assert.Null(await Fields.GetAsync(notes + 100));
    }

    [Fact]
    public async Task Change_applies_to_every_group_and_is_logged()
    {
        await InitAsync();
        var paidBy = await CreateFieldAsync(Select("Paid by", "Team"));
        var laser = await CreateGroupAsync("Laser cutters", new BookingFieldAssignment { FieldId = paidBy, Required = true });
        var printers = await CreateGroupAsync("3D printers", new BookingFieldAssignment { FieldId = paidBy });

        var field = (await Fields.GetAsync(paidBy))!.Value.Field;
        field.Choices.Add("Cost centre");
        Assert.True((await Fields.SaveAsync(Admin, field)).Succeeded);

        foreach (var group in new[] { laser, printers })
        {
            var assignment = Assert.Single((await Groups.GetAsync(group))!.FieldAssignments);
            Assert.Equal(["Team", "Cost centre"], assignment.Field!.Choices);
        }

        // Required stays per assignment.
        Assert.True((await Groups.GetAsync(laser))!.FieldAssignments[0].Required);
        Assert.False((await Groups.GetAsync(printers))!.FieldAssignments[0].Required);
        Assert.Equal([(EventTypes.Resources.FieldCreated, "Paid by"), (EventTypes.Resources.FieldChanged, "Paid by")],
            (await FieldEventsAsync()).Select(e => (e.Type, e.SubjectName)));
    }

    [Fact]
    public async Task Invalid_or_unknown_fields_are_rejected()
    {
        await InitAsync();
        var result = await Fields.SaveAsync(Admin, Select(" ", "Team"));
        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Field == ResourceFields.BookingField(0) && e.Code == ResourceIssueCodes.FieldLabelRequired);
        Assert.Contains(result.Errors, e => e.Field == ResourceFields.BookingFieldName(0) && e.Code == ResourceIssueCodes.FieldNameRequired);

        await CreateFieldAsync(Select("Paid by", "Team"));
        var duplicate = await Fields.SaveAsync(Admin, Select("paid by ", "Invoice"));
        Assert.Equal((ResourceIssueCodes.FieldNameDuplicate, ResourceFields.BookingFieldName(0)), (Assert.Single(duplicate.Errors).Code, duplicate.Errors[0].Field));

        var unknown = await Fields.SaveAsync(Admin, new BookingField { Id = 999, Name = "Purpose", Label = "Purpose", Type = BookingAttributeType.Text, MaxLength = 50 });
        Assert.Equal(ResourceIssueCodes.FieldNotFound, Assert.Single(unknown.Errors).Code);
        Assert.Equal(ResourceIssueCodes.FieldNotFound, Assert.Single((await Fields.DeleteAsync(Admin, 999)).Errors).Code);
    }

    [Fact]
    public async Task Field_turned_into_a_checklist_is_no_longer_required()
    {
        await InitAsync();
        var paidBy = await CreateFieldAsync(Select("Paid by", "Team"));
        var laser = await CreateGroupAsync("Laser cutters", new BookingFieldAssignment { FieldId = paidBy, Required = true });

        var field = (await Fields.GetAsync(paidBy))!.Value.Field;
        field.Type = BookingAttributeType.Checklist;
        field.Phase = BookingFieldPhase.Feedback;
        field.Choices = ["Lens cleaned"];
        Assert.True((await Fields.SaveAsync(Admin, field)).Succeeded);

        Assert.False(Assert.Single((await Groups.GetAsync(laser))!.FieldAssignments).Required);
    }

    [Fact]
    public async Task Field_in_use_cannot_be_deleted_and_names_its_users()
    {
        await InitAsync();
        var paidBy = await CreateFieldAsync(Select("Paid by", "Team"));
        await CreateGroupAsync("Laser cutters", new BookingFieldAssignment { FieldId = paidBy });
        await CreateResourceAsync("Prusa MK4", r => r.FieldAssignments = [new BookingFieldAssignment { FieldId = paidBy }]);

        var error = Assert.Single((await Fields.DeleteAsync(Admin, paidBy)).Errors);
        Assert.Equal((ResourceIssueCodes.FieldInUse, "Paid by", "Laser cutters, Prusa MK4"), (error.Code, error.Args[0], error.Args[1]));
        Assert.NotNull(await Fields.GetAsync(paidBy));

        var unused = await CreateFieldAsync(new BookingField { Name = "Notes", Label = "Notes", Type = BookingAttributeType.Text, MaxLength = 200 });
        Assert.True((await Fields.DeleteAsync(Admin, unused)).Succeeded);
        Assert.Null(await Fields.GetAsync(unused));
        Assert.Equal(EventTypes.Resources.FieldDeleted, (await FieldEventsAsync())[^1].Type);
    }

    [Fact]
    public async Task Fields_created_while_saving_a_group_or_resource_join_the_list_and_are_logged()
    {
        await InitAsync();
        var paidBy = Select("Paid by", "Team");
        await CreateGroupAsync("Laser cutters", BookingFieldAssignment.New(paidBy));
        await CreateResourceAsync("Prusa MK4", r => r.FieldAssignments = TestFields.Assign(
            new BookingField { Name = "Material", Label = "Material", Type = BookingAttributeType.Text, MaxLength = 100 }));

        Assert.Equal(["Material", "Paid by"], (await Fields.GetAllAsync()).Select(f => f.Label));
        Assert.Equal([(EventTypes.Resources.FieldCreated, "Paid by"), (EventTypes.Resources.FieldCreated, "Material")],
            (await FieldEventsAsync()).Select(e => (e.Type, e.SubjectName)));
    }

    [Fact]
    public async Task Assigning_a_missing_field_or_a_field_twice_is_rejected()
    {
        await InitAsync();
        var paidBy = await CreateFieldAsync(Select("Paid by", "Team"));

        var missing = await Groups.SaveAsync(Admin, new ResourceGroup { Name = "Laser cutters", DefaultScheduleId = Lab, FieldAssignments = [new() { FieldId = 999 }] });
        Assert.Equal((ResourceIssueCodes.FieldNotFound, ResourceFields.BookingField(0)), (missing.Errors[0].Code, missing.Errors[0].Field));

        var twice = await Groups.SaveAsync(Admin, new ResourceGroup
        {
            Name = "Laser cutters",
            DefaultScheduleId = Lab,
            FieldAssignments = [new() { FieldId = paidBy }, new() { FieldId = paidBy }],
        });
        Assert.Contains(twice.Errors, e => e.Code == ResourceIssueCodes.FieldAssignedTwice);
    }
}
