using Slotter.Authorization;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>Pages of the sortable lists.</summary>
public sealed class SortableListTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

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
