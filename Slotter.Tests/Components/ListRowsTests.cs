using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MudBlazor;
using Slotter.Bookables;
using Slotter.BlockedTimes;
using Slotter.Bookings;
using Slotter.Components;
using Slotter.Components.Pages.Users;
using Slotter.Events;
using Slotter.Resources;
using Slotter.Users;

namespace Slotter.Tests.Components;

/// <summary>Search and sort keys of the sortable lists.</summary>
public sealed class ListRowsTests : IDisposable
{
    private readonly ServiceProvider _services;
    private readonly IStringLocalizer<AppStrings> _l;

    public ListRowsTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLocalization();
        _services = services.BuildServiceProvider();
        _l = _services.GetRequiredService<IStringLocalizer<AppStrings>>();
    }

    public void Dispose() => _services.Dispose();

    [Theory]
    [InlineData(null, true)]
    [InlineData("  ", true)]
    [InlineData("laser", true)]
    [InlineData(" CUTTER ", true)]
    [InlineData("Workshop", true)]
    [InlineData("printer", false)]
    public void Search_matches_any_shown_text_ignoring_case(string? term, bool expected) =>
        Assert.Equal(expected, ListSearch.Matches(term, "Laser cutter", null, "Workshop"));

    [Fact]
    public void Resources_sort_by_name_descending_and_search()
    {
        ResourceSummary[] resources = [Resource("Laser cutter"), Resource("Prusa MK4"), Resource("Coffee machine")];

        var shown = resources.Where(r => ListRows.Matches("c", r)).OrderByDescending(r => r.Name).Select(r => r.Name);

        Assert.Equal(["Laser cutter", "Coffee machine"], shown);
        Assert.DoesNotContain(resources, r => ListRows.Matches("xyz", r));
    }

    [Fact]
    public void Resources_are_found_by_group_and_schedule() =>
        Assert.True(ListRows.Matches("wood", Resource("Saw", group: "Woodshop")) && ListRows.Matches("week", Resource("Saw", schedule: "Weekdays")));

    [Fact]
    public void Blocked_times_are_found_by_reason_resource_and_creator()
    {
        var maintenance = Blocked("Maintenance", ["Laser cutter"], Person("anna", "Anna Smith"));
        var inventory = Blocked("Inventory", ["Prusa MK4"], null);

        Assert.Equal([maintenance], new[] { maintenance, inventory }.Where(b => ListRows.Matches("maint", b, _l)));
        Assert.True(ListRows.Matches("laser", maintenance, _l));
        Assert.True(ListRows.Matches("smith", maintenance, _l));
        Assert.True(ListRows.Matches(_l["Booking_DeletedUser"], inventory, _l));
    }

    [Fact]
    public void Blocked_time_of_an_event_shows_and_sorts_by_the_event_name()
    {
        var blocked = Blocked("", ["Laser cutter"], null) with { Event = new EventLink(1, "Laser introduction") };

        Assert.Equal("Laser introduction", ListRows.Reason(blocked));
        Assert.True(ListRows.Matches("introduction", blocked, _l));
    }

    [Fact]
    public void Resource_blocked_with_a_number_shows_it() =>
        Assert.Equal("Laser cutter, Prusa MK4 (1 of 4)",
            ListRows.Resources(Blocked("", ["Laser cutter", "Prusa MK4"], null) with { Instances = [null, 1], Totals = [1, 4] }, _l));

    [Fact]
    public void Events_sort_by_name_and_are_found_by_resource_and_responsible_user()
    {
        var resin = Event("Resin workshop", Person("jdoe", null));
        var laser = Event("Laser introduction", null) with
        {
            Resources = [new EventResourceSummary(1, "Laser cutter", EventResourceMode.Use, null, 1)],
        };

        Assert.Equal(["Laser introduction", "Resin workshop"], new[] { resin, laser }.OrderBy(e => e.Name).Select(e => e.Name));
        Assert.True(ListRows.Matches("cutter", laser, _l));
        Assert.True(ListRows.Matches("jdoe", resin, _l));
        Assert.False(ListRows.Matches("jdoe", laser, _l));
    }

    [Fact]
    public void Events_without_registration_or_fee_sort_first()
    {
        var open = Event("Open", null) with { RegistrationEnabled = true, Registered = 0, Fee = 5m };
        var closed = Event("Closed", null);

        Assert.True(ListRows.RegisteredKey(closed) < ListRows.RegisteredKey(open));
        Assert.True(ListRows.FeeKey(closed) < ListRows.FeeKey(open));
    }

    [Fact]
    public void Participants_are_found_by_name_and_email()
    {
        Participant[] participants = [Participant(Person("jdoe", "John Doe"), "j@example.org"), Participant(Person("anna", null), "a@example.org")];

        Assert.Equal(["anna"], participants.Where(p => ListRows.Matches("anna", p, _l)).Select(p => p.User!.UserName));
        Assert.Equal(["jdoe"], participants.Where(p => ListRows.Matches("j@example", p, _l)).Select(p => p.User!.UserName));
    }

    [Fact]
    public void Deleted_user_is_named_as_such() => Assert.Equal(_l["Booking_DeletedUser"].Value, ListRows.Person(null, _l));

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

    private static BookingPerson Person(string userName, string? fullName) => new(userName, userName, fullName);

    private static ResourceSummary Resource(string name, string? group = null, string schedule = "Default") =>
        new(1, name, null, group, 0m, PriceUnit.Hour, 1, schedule, true, []);

    private static BlockedTimeSummary Blocked(string reason, string[] resources, BookingPerson? createdBy) =>
        new(1, [], resources, new DateTime(2027, 1, 1, 8, 0, 0), null, resources.Select(_ => (int?)null).ToList(),
            resources.Select(_ => 1).ToList(), reason, createdBy, DateTime.MinValue, false);

    private static EventSummary Event(string name, BookingPerson? responsible) =>
        new(1, name, null, new DateTime(2027, 1, 1, 9, 0, 0), new DateTime(2027, 1, 1, 11, 0, 0), null, null, responsible, [],
            EventStatus.Scheduled, null, null, DateTime.MinValue, false, false);

    private static Participant Participant(BookingPerson user, string email) =>
        new(1, user, email, DateTime.MinValue, EventRegistrationStatus.Registered, null, null, null, null, null, null, []);
}
