using System.Reflection;
using Slotter.Announcements;
using Slotter.Bookables;

namespace Slotter.Tests.Bookables;

/// <summary>
/// Guards the explicit property lists of the <c>CopyAsNew</c> methods, child rows included: a new property fails here until it is
/// copied or listed as not copied.
/// </summary>
public class CopyAsNewTests
{
    private static string[] Properties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite).Select(p => p.Name).Order().ToArray();

    /// <summary>
    /// Copied: taken from the original. Not copied: keys, links to the original, normalized names, navigations and input-only lists.
    /// </summary>
    public static TheoryData<Type, string[], string[]> CopiedTypes => new()
    {
        {
            typeof(Resource),
            ["Name", "Description", "Price", "PriceUnit", "Instances", "SlotMinutes", "MinDurationMinutes", "BufferBeforeMinutes", "BufferAfterMinutes", "DefaultScheduleId", "EndRule",
                "CancellationDeadlineMinutes", "GroupId", "Group", "BookableByAll", "Overrides", "Own", "OwnDefaultScheduleId", "OwnAccessRoles", "OwnRoleSchedules", "Options",
                "BookingFields", "Translations"],
            ["Id", "NormalizedName", "NewOptions"]
        },
        { typeof(ResourceRole), ["RoleId"], ["ResourceId"] },
        { typeof(ResourceOptionAssignment), ["OptionId", "Required"], ["ResourceId", "Option"] },
        { typeof(ResourceRoleSchedule), ["RoleId", "ScheduleId"], ["ResourceId"] },
        {
            typeof(Slotter.Bookings.BookingField),
            ["Position", "Label", "Type", "Required", "MaxLength", "Choices", "Url", "Phase", "FilledBy"],
            ["Id", "ResourceId", "ResourceGroupId"]
        },
        { typeof(ResourceOption), ["Name", "Description", "Values", "Translations"], ["Id", "NormalizedName"] },
        { typeof(ResourceOptionValue), ["Name", "Position", "Price", "PriceUnit", "PriceMode", "UsableByAll", "Roles", "SlotMinutes", "MinDurationMinutes", "EndRule", "Translations"], ["Id", "OptionId", "NormalizedName"] },
        { typeof(ResourceOptionValueRole), ["RoleId"], ["ValueId"] },
        { typeof(Announcement), ["Title", "Text", "VisibleFrom", "VisibleUntil", "Pinned", "Audience", "Roles", "Translations"], ["Id", "CreatedAt", "EmailSentAt", "EmailRecipients"] },
        { typeof(AnnouncementRole), ["RoleId"], ["AnnouncementId"] },
    };

    [Theory]
    [MemberData(nameof(CopiedTypes))]
    public void Copy_covers_every_property(Type type, string[] copied, string[] notCopied) =>
        Assert.Equal(copied.Concat(notCopied).Order(), Properties(type));

    [Fact]
    public void Copy_shares_no_child_objects_with_the_original()
    {
        var resource = new Resource
        {
            Id = 7,
            Name = "Laser",
            OwnAccessRoles = [new ResourceRole { ResourceId = 7, RoleId = "r" }],
            Options = [new ResourceOptionAssignment { ResourceId = 7, OptionId = 1 }],
            OwnRoleSchedules = [new ResourceRoleSchedule { ResourceId = 7, RoleId = "r", ScheduleId = 2 }],
            BookingFields = [new Slotter.Bookings.BookingField { Id = 3, ResourceId = 7, Label = "Cost centre", Choices = ["a"] }],
        };

        var copy = resource.CopyAsNew("Laser 2");

        Assert.Equal((0, "Laser 2"), (copy.Id, copy.Name));
        Assert.Equal(0, copy.OwnAccessRoles.Single().ResourceId);
        Assert.Equal(0, copy.Options.Single().ResourceId);
        Assert.Equal(0, copy.OwnRoleSchedules.Single().ResourceId);
        Assert.NotSame(resource.OwnAccessRoles[0], copy.OwnAccessRoles[0]);
        Assert.Equal((0, (int?)null, "Cost centre"), (copy.BookingFields[0].Id, copy.BookingFields[0].ResourceId, copy.BookingFields[0].Label));
        Assert.NotSame(resource.BookingFields[0].Choices, copy.BookingFields[0].Choices);
    }

    [Fact]
    public void Copy_keeps_the_group_and_the_overrides_with_their_values()
    {
        var group = new ResourceGroup { Id = 3, Name = "Lasers", Defaults = { Price = 4m } };
        var resource = new Resource { Name = "Laser", GroupId = 3, Group = group, Overrides = ResourceOverrides.SlotLength, Own = { SlotMinutes = 60 } };

        var copy = resource.CopyAsNew("Laser 2");

        Assert.Equal((3, ResourceOverrides.SlotLength, 60, 4m), (copy.GroupId, copy.Overrides, copy.SlotMinutes, copy.Price));
        Assert.NotSame(resource.Own, copy.Own);
    }

    [Fact]
    public void Copy_keeps_prices_with_their_units()
    {
        var resource = new Resource { Name = "Sewing machine", Price = 20m, PriceUnit = PriceUnit.Day };
        var option = new ResourceOption
        {
            Name = "Booking type",
            Values = [new ResourceOptionValue { Name = "Lending", Price = 5m, PriceUnit = PriceUnit.Day, PriceMode = PriceMode.Replaces }],
        };

        var value = option.CopyAsNew("Copy").Values.Single();

        Assert.Equal((20m, PriceUnit.Day), (resource.CopyAsNew("Copy").Price, resource.CopyAsNew("Copy").PriceUnit));
        Assert.Equal((5m, PriceUnit.Day, PriceMode.Replaces), (value.Price, value.PriceUnit, value.PriceMode));
    }
}
