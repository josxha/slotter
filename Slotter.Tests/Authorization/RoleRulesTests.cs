using Slotter.Authorization;

namespace Slotter.Tests.Authorization;

public class RoleRulesTests
{
    [Theory]
    [InlineData("", RoleIssueCodes.NameRequired)]
    [InlineData("   ", RoleIssueCodes.NameRequired)]
    [InlineData(null, RoleIssueCodes.NameRequired)]
    [InlineData("Student assistant", null)]
    public void Validates_trimmed_name(string? name, string? expected) =>
        Assert.Equal(expected, RoleRules.ValidateName(RoleRules.NormalizeName(name)));

    [Fact]
    public void Name_length_limit()
    {
        Assert.Null(RoleRules.ValidateName(new string('a', RoleRules.NameMaxLength)));
        Assert.Equal(RoleIssueCodes.NameTooLong, RoleRules.ValidateName(new string('a', RoleRules.NameMaxLength + 1)));
    }

    [Fact]
    public void Administrator_is_built_in()
    {
        Assert.True(RoleRules.IsBuiltIn("ADMINISTRATOR"));
        Assert.False(RoleRules.IsBuiltIn("STUDENT ASSISTANT"));
    }

    [Fact]
    public void Filter_drops_unknown_and_duplicates_and_keeps_catalog_order()
    {
        var result = RoleRules.FilterPermissions(["Unknown", Permissions.ManageRoles, null, Permissions.ManageOpeningHours, Permissions.ManageRoles]);
        Assert.Equal([Permissions.ManageOpeningHours, Permissions.ManageRoles], result);
    }

    [Fact]
    public void Catalog_contains_initial_permissions() =>
        Assert.Equal([Permissions.ManageOpeningHours, Permissions.ManageRoles, Permissions.ViewEventLog, Permissions.ManageUsers, Permissions.ManageResources, Permissions.BookResources, Permissions.BookForOthers, Permissions.BookWithoutAccess, Permissions.ViewBookings, Permissions.CompleteBookings, Permissions.IgnoreBufferTimes, Permissions.IgnoreMinimumDuration, Permissions.ManageBlockedTimes, Permissions.ManageEvents, Permissions.CleanUpData, Permissions.ManageAnnouncements, Permissions.ManageBackups, Permissions.RestoreBackups, Permissions.ManageMaterials, Permissions.SellMaterials, Permissions.TakeInventory], Permissions.All);

    [Fact]
    public void Every_permission_in_exactly_one_category() =>
        Assert.Equal(Permissions.All.Order(), Permissions.Categories.SelectMany(c => c.Permissions).Order());

    [Fact]
    public void Copy_takes_only_permissions_the_actor_holds()
    {
        var held = new HashSet<string> { Permissions.BookResources, Permissions.ManageRoles };

        Assert.Equal([Permissions.BookResources], RoleRules.PassableSubset(held, [Permissions.BookResources, Permissions.ManageUsers]));
    }
}
