using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Slotter.Components.Shared;

namespace Slotter.Tests.Components;

public sealed class StatusMessagesTests : IDisposable
{
    private readonly BunitContext context = new();

    private NavigationManager navigation => context.Services.GetRequiredService<NavigationManager>();

    private StatusMessages Create() => new(navigation);

    public void Dispose() => context.Dispose();

    [Fact]
    public void New_set_replaces_the_previous_one()
    {
        var status = Create();
        status.Show(StatusMessages.FormArea, StatusMessage.Error("Not saved."));
        status.Show(StatusMessages.PageArea, StatusMessage.Success("Deleted."));

        var message = Assert.Single(status.Messages);
        Assert.Equal(("Deleted.", Severity.Success), (message.Text, message.Severity));
        Assert.Equal(StatusMessages.PageArea, status.Area);
    }

    [Fact]
    public void Messages_of_one_action_are_shown_together()
    {
        var status = Create();
        status.Show(StatusMessages.PageArea, StatusMessage.Error("In use by A."), StatusMessage.Error("In use by B."));

        Assert.Equal(["In use by A.", "In use by B."], status.Messages.Select(m => m.Text));
    }

    [Fact]
    public void Repeated_text_gets_a_new_id()
    {
        var status = Create();
        status.Show(StatusMessages.FormArea, StatusMessage.Error("Not saved."));
        var first = status.Messages[0];
        status.Show(StatusMessages.FormArea, StatusMessage.Error("Not saved."));

        Assert.NotEqual(first.Id, status.Messages[0].Id);
    }

    [Fact]
    public void Show_on_next_page_keeps_the_set_for_one_navigation()
    {
        var status = Create();
        status.ShowOnNextPage(StatusMessage.Success("Saved."));

        navigation.NavigateTo("/resources");
        Assert.Equal("Saved.", Assert.Single(status.Messages).Text);

        navigation.NavigateTo("/bookings");
        Assert.Empty(status.Messages);
    }

    [Fact]
    public void Set_kept_for_the_next_page_shows_nowhere_before_the_navigation()
    {
        var status = Create();
        status.Register(StatusMessages.PageArea);
        status.ShowOnNextPage(StatusMessage.Success("Saved."));

        Assert.Empty(status.For(StatusMessages.PageArea));
        Assert.Empty(status.For(StatusMessages.LayoutArea));
        var changes = 0;
        status.Changed += () => changes++;

        navigation.NavigateTo("/resources");
        Assert.Single(status.For(StatusMessages.PageArea));
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Navigation_clears_messages_of_the_current_page()
    {
        var status = Create();
        status.Show(StatusMessages.PageArea, StatusMessage.Success("Deleted."));

        navigation.NavigateTo("/resources");

        Assert.Empty(status.Messages);
    }

    [Fact]
    public void Query_change_on_the_same_page_keeps_messages()
    {
        var status = Create();
        navigation.NavigateTo("/calendar?date=2027-01-04");
        status.Show(StatusMessages.PageArea, StatusMessage.Success("Saved."));

        navigation.NavigateTo("/calendar?date=2027-01-11", replace: true);

        Assert.Single(status.Messages);
    }

    [Fact]
    public void Kept_set_survives_a_page_rewriting_its_query_after_the_redirect()
    {
        var status = Create();
        navigation.NavigateTo("/book");
        status.ShowOnNextPage(StatusMessage.Success("Booked."));

        navigation.NavigateTo("/calendar");
        navigation.NavigateTo("/calendar?date=2027-01-04&view=week", replace: true);
        Assert.Single(status.Messages);

        navigation.NavigateTo("/bookings");
        Assert.Empty(status.Messages);
    }

    [Fact]
    public void Clear_removes_only_messages_of_that_area()
    {
        var status = Create();
        status.Show(StatusMessages.PageArea, StatusMessage.Success("Saved."));
        status.Clear(StatusMessages.CalendarArea);
        Assert.Single(status.Messages);

        status.Show(StatusMessages.CalendarArea, StatusMessage.Warning("Cannot be booked."));
        status.Clear(StatusMessages.CalendarArea);
        Assert.Empty(status.Messages);
    }

    [Fact]
    public void Dismiss_removes_one_message_and_notifies()
    {
        var status = Create();
        status.Show(StatusMessages.PageArea, StatusMessage.Error("A."), StatusMessage.Error("B."));
        var changes = 0;
        status.Changed += () => changes++;

        status.Dismiss(status.Messages[0]);

        Assert.Equal("B.", Assert.Single(status.Messages).Text);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Dismissing_a_message_that_is_no_longer_shown_changes_nothing()
    {
        var status = Create();
        status.Show(StatusMessages.PageArea, StatusMessage.Error("A."));
        var old = status.Messages[0];
        status.Show(StatusMessages.PageArea, StatusMessage.Error("B."));
        var changes = 0;
        status.Changed += () => changes++;

        status.Dismiss(old);

        Assert.Equal("B.", Assert.Single(status.Messages).Text);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void Page_area_shows_a_set_whose_area_is_not_rendered()
    {
        var status = Create();
        status.Show(StatusMessages.FormArea, StatusMessage.Error("Not saved."));
        Assert.Single(status.For(StatusMessages.PageArea));

        status.Register(StatusMessages.FormArea);
        Assert.Empty(status.For(StatusMessages.PageArea));
        Assert.Single(status.For(StatusMessages.FormArea));

        status.Unregister(StatusMessages.FormArea);
        Assert.Single(status.For(StatusMessages.PageArea));
    }

    [Fact]
    public void Layout_area_shows_a_set_only_without_page_area()
    {
        var status = Create();
        status.Register(StatusMessages.LayoutArea);
        status.Show(StatusMessages.PageArea, StatusMessage.Success("Saved."));
        Assert.Single(status.For(StatusMessages.LayoutArea));

        status.Register(StatusMessages.PageArea);
        Assert.Empty(status.For(StatusMessages.LayoutArea));
        Assert.Single(status.For(StatusMessages.PageArea));
    }

    [Fact]
    public void Other_areas_show_only_their_own_set()
    {
        var status = Create();
        status.Register(StatusMessages.CalendarArea);
        status.Show(StatusMessages.PageArea, StatusMessage.Success("Saved."));

        Assert.Empty(status.For(StatusMessages.CalendarArea));
    }
}
