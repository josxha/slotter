using Slotter.Bookings;
using Slotter.Components.Shared;

namespace Slotter.Components.Pages.Bookables;

/// <summary>A row of <see cref="BookingFieldAssignmentList"/>: an assigned field of the list or, with <see cref="New"/>, a field to create.</summary>
public sealed class FieldAssignmentRow
{
    /// <summary>0 while no field is chosen; unused for a new field.</summary>
    public int FieldId { get; set; }

    public bool Required { get; set; }

    /// <summary>A field created in the list when the form is saved; its "required" is the assignment's.</summary>
    public FieldModel? New { get; set; }

    public static FieldAssignmentRow From(BookingFieldAssignment a) => new() { FieldId = a.FieldId, Required = a.Required };

    public BookingFieldAssignment ToAssignment() =>
        New is null ? new BookingFieldAssignment { FieldId = FieldId, Required = Required } : BookingFieldAssignment.New(New.ToField());

    public static List<FieldAssignmentRow> From(IEnumerable<BookingFieldAssignment> assignments) =>
        assignments.OrderBy(a => a.Position).Select(From).ToList();
}
