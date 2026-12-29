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
                "CancellationDeadlineMinutes", "BookingHorizonMinutes", "GroupId", "Group", "BookableByAll", "Overrides", "Own", "OwnDefaultScheduleId", "OwnAccessRoles", "OwnRoleSchedules", "Options",
                "FieldAssignments", "Translations", "Kind", "SetId", "Lendable", "LateFeeKind", "LateFee", "LateFeeUnit"],
            ["Id", "NormalizedName", "NewOptions", "Set", "Members"]
        },
        { typeof(ResourceRole), ["RoleId"], ["ResourceId"] },
        { typeof(ResourceOptionAssignment), ["OptionId", "Required"], ["ResourceId", "Option"] },
        { typeof(ResourceRoleSchedule), ["RoleId", "ScheduleId"], ["ResourceId"] },
        {
            typeof(Slotter.Bookings.BookingField),
            ["Name", "Label", "Type", "MaxLength", "Choices", "Url", "Phase", "FilledBy"],
            ["Id", "NormalizedName", "Required"]
        },
        { typeof(Slotter.Bookings.BookingFieldAssignment), ["FieldId", "Position", "Required"], ["Id", "ResourceId", "ResourceGroupId", "Field"] },
        { typeof(ResourceOption), ["Name", "DisplayName", "Description", "Values", "Translations"], ["Id", "NormalizedName"] },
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
            FieldAssignments = [new Slotter.Bookings.BookingFieldAssignment { Id = 4, ResourceId = 7, FieldId = 3, Position = 1, Required = true }],
        };

        var copy = resource.CopyAsNew("Laser 2");

        Assert.Equal((0, "Laser 2"), (copy.Id, copy.Name));
        Assert.Equal(0, copy.OwnAccessRoles.Single().ResourceId);
        Assert.Equal(0, copy.Options.Single().ResourceId);
        Assert.Equal(0, copy.OwnRoleSchedules.Single().ResourceId);
        Assert.NotSame(resource.OwnAccessRoles[0], copy.OwnAccessRoles[0]);
        Assert.Equal((0, (int?)null, 3, 1, true), (copy.FieldAssignments[0].Id, copy.FieldAssignments[0].ResourceId, copy.FieldAssignments[0].FieldId,
            copy.FieldAssignments[0].Position, copy.FieldAssignments[0].Required));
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

    /// <summary>The copy is shown like the original in every language: without a display name, the original's name becomes it.</summary>
    [Fact]
    public void Copy_of_an_option_is_shown_like_the_original()
    {
        var plain = new ResourceOption { Name = "Material", Translations = { ["de"] = new Slotter.Localization.ContentTranslation("Werkstoff") } };
        var named = new ResourceOption { Name = "Material (no TPU)", DisplayName = "Filament" };

        var copy = plain.CopyAsNew("Material (copy)");
        Assert.Equal(("Material (copy)", "Material", "Werkstoff"), (copy.Name, copy.ShownName, Slotter.Localization.Localized.Name(copy, "de")));
        Assert.Equal("Filament", named.CopyAsNew("Material (no TPU) (copy)").ShownName);
    }
}
