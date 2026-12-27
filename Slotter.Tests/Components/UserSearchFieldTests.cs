using Bunit;
using Microsoft.AspNetCore.Components;
using Slotter.Authorization;
using Slotter.Components.Pages.Bookings;
using Slotter.Components.Pages.EventLog;
using Slotter.Components.Pages.Events;
using Slotter.Components.Pages.Roles;
using Slotter.Events;

namespace Slotter.Tests.Components;

/// <summary>User search fields have no dropdown button and hint to type for suggestions.</summary>
public sealed class UserSearchFieldTests : PageTestContext
{
    private const string Hint = "Type a name, user name or email for suggestions";

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        UseOnRendererSide<EventActions>();
        await SignInAsync("admin", [.. Permissions.All]);
        await ResourceAsync("Laser cutter");
    }

    private static void AssertSearchField<TPage>(IRenderedComponent<TPage> page, string label) where TPage : IComponent =>
        page.WaitForAssertion(() =>
        {
            var input = Field(page, label);
            Assert.Equal(Hint, input.GetAttribute("placeholder"));
            Assert.Null(input.Closest(".mud-input")!.QuerySelector(".mud-input-adornment"));
        });

    [Fact]
    public void Book_for() => AssertSearchField(RenderPage<BookingWizard>(), "Book for");

    [Fact]
    public void Event_responsible() => AssertSearchField(RenderPage<EventEdit>(), "Responsible");

    [Fact]
    public void Event_log_user() => AssertSearchField(RenderPage<EventLogPage>(), "User");

    [Fact]
    public async Task Role_member()
    {
        var result = await WithAsync<RoleService, RoleResult>(s => s.SaveAsync(User, null, "Student assistant", [Permissions.BookResources]));
        Assert.True(result.Succeeded);
        AssertSearchField(RenderPage<RoleEdit>(p => p.Add(x => x.Id, result.Id)), "Add user");
    }
}
