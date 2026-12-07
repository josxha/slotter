using MudBlazor;
using Slotter.Authorization;
using Slotter.Components;
using Slotter.Components.Pages.Users;
using Slotter.Tests.Web;
using Slotter.Users;

namespace Slotter.Tests.Components;

/// <summary>Search and sorting of the lists shown with a data grid.</summary>
public sealed class SortableListTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Theory]
    [InlineData(null, true)]
    [InlineData("  ", true)]
    [InlineData("laser", true)]
    [InlineData(" CUTTER ", true)]
    [InlineData("Workshop", true)]
    [InlineData("printer", false)]
    public void Search_matches_any_shown_text_ignoring_case(string? term, bool expected) =>
        Assert.Equal(expected, ListSearch.Matches(term, "Laser cutter", null, "Workshop"));

    [Theory]
    [InlineData(nameof(UserSummary.UserName), false, UserSortField.UserName)]
    [InlineData(nameof(UserSummary.FullName), true, UserSortField.Name)]
    [InlineData(nameof(UserSummary.Email), false, UserSortField.Email)]
    [InlineData(nameof(UserSummary.LastActivityAt), true, UserSortField.LastActivity)]
    [InlineData("Roles", false, UserSortField.UserName)]
    public void User_list_column_maps_to_the_server_sort(string column, bool descending, UserSortField field) =>
        Assert.Equal(new UserSort(field, descending), UserListSort.From(new SortDefinition<UserSummary>(column, descending, 0, _ => "")));

    [Fact]
    public void User_list_without_sorted_column_sorts_by_user_name() => Assert.Equal(new UserSort(), UserListSort.From(null));

    [Fact]
    public async Task User_list_is_a_sortable_grid()
    {
        using var admin = await _factory.SignedInClientAsync("admin", Permissions.ManageUsers);

        var html = await admin.GetStringAsync("/users");

        Assert.Contains("data-testid=\"users\"", html);
        Assert.Contains("mud-data-grid", html);
        Assert.Contains("href=\"users/", html);
    }
}
