using Slotter.Events;

namespace Slotter.Tests.Events;

public sealed class EventRegistrationRulesTests
{
    private static readonly DateTime Start = new(2027, 1, 4, 13, 0, 0);
    private static readonly DateTime End = Start.AddHours(2);

    private static RegistrationEventState Event(
        EventStatus status = EventStatus.Scheduled,
        bool enabled = true,
        EventRegistrationAccess access = EventRegistrationAccess.AllUsers,
        int? places = null,
        int active = 0,
        params string[] roles) =>
        new(status, Start, End, enabled, access, roles.ToHashSet(), places, active);

    private static RegistrationUserState User(EventRegistrationStatus? registration = null, bool admin = false, bool manager = false,
        params string[] roles) =>
        new(roles.ToHashSet(), admin, manager, registration);

    [Fact]
    public void Access_by_role_or_for_all()
    {
        Assert.True(EventRegistrationRules.HasAccess(Event(), User()));
        var restricted = Event(access: EventRegistrationAccess.Roles, roles: "staff");
        Assert.False(EventRegistrationRules.HasAccess(restricted, User(roles: "member")));
        Assert.True(EventRegistrationRules.HasAccess(restricted, User(roles: ["member", "staff"])));
        Assert.True(EventRegistrationRules.HasAccess(restricted, User(admin: true)));
    }

    [Fact]
    public void View()
    {
        var restricted = Event(access: EventRegistrationAccess.Roles, roles: "staff");
        Assert.False(EventRegistrationRules.CanView(restricted, User()));
        Assert.True(EventRegistrationRules.CanView(restricted, User(manager: true)));
        Assert.True(EventRegistrationRules.CanView(restricted, User(EventRegistrationStatus.Cancelled)));
        Assert.True(EventRegistrationRules.CanView(Event(places: 1, active: 1), User()));
        Assert.False(EventRegistrationRules.CanView(Event(enabled: false), User()));
        Assert.False(EventRegistrationRules.CanView(Event(EventStatus.Cancelled), User()));
        Assert.True(EventRegistrationRules.CanView(Event(EventStatus.Cancelled), User(EventRegistrationStatus.Cancelled)));
        Assert.True(EventRegistrationRules.CanView(Event(enabled: false), User() with { IsResponsible = true }));
    }

    [Fact]
    public void Register_problems_in_order()
    {
        var before = Start.AddMinutes(-1);
        Assert.Null(EventRegistrationRules.RegisterProblem(Event(), User(), before));
        Assert.Null(EventRegistrationRules.RegisterProblem(Event(), User(EventRegistrationStatus.Cancelled), before));
        Assert.Equal(RegistrationProblemCode.NotOpen, EventRegistrationRules.RegisterProblem(Event(enabled: false), User(), before));
        Assert.Equal(RegistrationProblemCode.NotOpen, EventRegistrationRules.RegisterProblem(Event(EventStatus.Cancelled), User(), before));
        Assert.Equal(RegistrationProblemCode.Closed, EventRegistrationRules.RegisterProblem(Event(), User(), Start));
        Assert.Equal(RegistrationProblemCode.AlreadyRegistered,
            EventRegistrationRules.RegisterProblem(Event(places: 1, active: 1), User(EventRegistrationStatus.Registered), before));
        Assert.Equal(RegistrationProblemCode.NoAccess,
            EventRegistrationRules.RegisterProblem(Event(access: EventRegistrationAccess.Roles, places: 1, active: 1, roles: "staff"), User(manager: true), before));
        Assert.Equal(RegistrationProblemCode.NoPlacesLeft, EventRegistrationRules.RegisterProblem(Event(places: 2, active: 2), User(), before));
        Assert.Null(EventRegistrationRules.RegisterProblem(Event(places: 2, active: 1), User(), before));
    }

    [Fact]
    public void Cancel_remove_and_complete_by_time()
    {
        var ev = Event();
        Assert.Null(EventRegistrationRules.CancelOwnProblem(ev, EventRegistrationStatus.Registered, Start.AddMinutes(-1)));
        Assert.Equal(RegistrationProblemCode.Closed, EventRegistrationRules.CancelOwnProblem(ev, EventRegistrationStatus.Registered, Start));
        Assert.Equal(RegistrationProblemCode.NotRegistered, EventRegistrationRules.CancelOwnProblem(ev, null, Start.AddMinutes(-1)));
        Assert.Equal(RegistrationProblemCode.NotRegistered,
            EventRegistrationRules.CancelOwnProblem(ev, EventRegistrationStatus.Cancelled, Start.AddMinutes(-1)));

        Assert.Null(EventRegistrationRules.RemoveProblem(ev, EventRegistrationStatus.Registered, End.AddMinutes(-1)));
        Assert.Equal(RegistrationProblemCode.Ended, EventRegistrationRules.RemoveProblem(ev, EventRegistrationStatus.Registered, End));
        Assert.Equal(RegistrationProblemCode.NotRegistered, EventRegistrationRules.RemoveProblem(ev, EventRegistrationStatus.Cancelled, Start));

        Assert.Equal(RegistrationProblemCode.NotStarted,
            EventRegistrationRules.CompleteProblem(ev, EventRegistrationStatus.Registered, Start.AddMinutes(-1)));
        Assert.Null(EventRegistrationRules.CompleteProblem(ev, EventRegistrationStatus.Registered, Start));
        Assert.Null(EventRegistrationRules.CompleteProblem(ev, EventRegistrationStatus.Registered, End.AddDays(30)));
        Assert.Equal(RegistrationProblemCode.NotRegistered, EventRegistrationRules.CompleteProblem(ev, EventRegistrationStatus.Cancelled, End));
    }

    [Theory]
    [InlineData(null, 3, null)]
    [InlineData(5, 3, 2)]
    [InlineData(2, 3, 0)]
    public void Free_places(int? places, int active, int? expected) =>
        Assert.Equal(expected, EventRegistrationRules.FreePlaces(places, active));

    [Fact]
    public void Waiting_list()
    {
        var before = Start.AddHours(-1);
        var full = Event(places: 1, active: 1);
        Assert.Null(EventRegistrationRules.JoinWaitingListProblem(full, User(), before));
        Assert.Null(EventRegistrationRules.JoinWaitingListProblem(full, User(EventRegistrationStatus.WaitingEnded), before));
        Assert.Equal(RegistrationProblemCode.PlacesLeft, EventRegistrationRules.JoinWaitingListProblem(Event(places: 2, active: 1), User(), before));
        Assert.Equal(RegistrationProblemCode.AlreadyWaiting, EventRegistrationRules.JoinWaitingListProblem(full, User(EventRegistrationStatus.Waiting), before));
        Assert.Null(EventRegistrationRules.RegisterProblem(Event(), User(EventRegistrationStatus.Waiting), before));
        Assert.Equal(RegistrationProblemCode.AlreadyWaiting, EventRegistrationRules.JoinWaitingListProblem(Event(), User(EventRegistrationStatus.Waiting), before));
        Assert.Equal(RegistrationProblemCode.Closed, EventRegistrationRules.JoinWaitingListProblem(full, User(), Start));
        Assert.True(EventRegistrationRules.CanView(Event(access: EventRegistrationAccess.Roles, roles: "staff"), User(EventRegistrationStatus.WaitingEnded)));

        Assert.Null(EventRegistrationRules.LeaveWaitingListProblem(full, EventRegistrationStatus.Waiting, before));
        Assert.Equal(RegistrationProblemCode.Closed, EventRegistrationRules.LeaveWaitingListProblem(full, EventRegistrationStatus.Waiting, Start));
        Assert.Equal(RegistrationProblemCode.NotWaiting, EventRegistrationRules.LeaveWaitingListProblem(full, EventRegistrationStatus.Registered, before));

        Assert.Equal(1, EventRegistrationRules.AnnounceableFreePlaces(Event(places: 3, active: 2), before));
        Assert.Equal(0, EventRegistrationRules.AnnounceableFreePlaces(full, before));
        Assert.Equal(EventRegistrationRules.UnlimitedPlaces, EventRegistrationRules.AnnounceableFreePlaces(Event(), before));
        Assert.Equal(0, EventRegistrationRules.AnnounceableFreePlaces(Event(places: 3), Start));
        Assert.Equal(0, EventRegistrationRules.AnnounceableFreePlaces(Event(enabled: false, places: 3), before));
        Assert.Equal(0, EventRegistrationRules.AnnounceableFreePlaces(Event(EventStatus.Cancelled, places: 3), before));
    }
}
