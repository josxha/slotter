using System.Reflection;
using Slotter.Bookables;

namespace Slotter.Tests.Bookables;

/// <summary>
/// Guards the explicit property lists of the <c>CopyAsNew</c> methods: a new property fails here until it is copied or
/// listed as not copied.
/// </summary>
public class CopyAsNewTests
{
    private static string[] Properties<T>() =>
        typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite).Select(p => p.Name).Order().ToArray();

    [Fact]
    public void Resource_copy_covers_every_property()
    {
        string[] copied = ["Name", "Description", "PricePerHour", "Instances", "SlotMinutes", "MinDurationMinutes", "DefaultScheduleId",
            "EndRule", "CancellationDeadlineMinutes", "GroupId", "BookableByAll", "Options", "Roles", "RoleSchedules"];
        string[] notCopied = ["Id", "NormalizedName", "DefaultSchedule", "Group"];
        Assert.Equal(copied.Concat(notCopied).Order(), Properties<Resource>());
    }

    [Fact]
    public void Option_copy_covers_every_property()
    {
        Assert.Equal(new[] { "Description", "Id", "Name", "NormalizedName", "Values" }, Properties<ResourceOption>());
        Assert.Equal(new[] { "Id", "Name", "NormalizedName", "OptionId", "PriceMode", "PricePerHour", "Roles", "UsableByAll" },
            Properties<ResourceOptionValue>());
    }

    [Fact]
    public void Copy_shares_no_child_objects_with_the_original()
    {
        var resource = new Resource
        {
            Id = 7,
            Name = "Laser",
            Roles = [new ResourceRole { ResourceId = 7, RoleId = "r" }],
            Options = [new ResourceOptionAssignment { ResourceId = 7, OptionId = 1 }],
            RoleSchedules = [new ResourceRoleSchedule { ResourceId = 7, RoleId = "r", ScheduleId = 2 }],
        };

        var copy = resource.CopyAsNew("Laser 2");

        Assert.Equal((0, "Laser 2"), (copy.Id, copy.Name));
        Assert.Equal(0, copy.Roles.Single().ResourceId);
        Assert.Equal(0, copy.Options.Single().ResourceId);
        Assert.Equal(0, copy.RoleSchedules.Single().ResourceId);
        Assert.NotSame(resource.Roles[0], copy.Roles[0]);
    }
}
