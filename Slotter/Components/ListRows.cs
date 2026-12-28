using Slotter.Localization;
using Microsoft.Extensions.Localization;
using Slotter.Bookables;
using Slotter.BlockedTimes;
using Slotter.Bookings;
using Slotter.Events;

namespace Slotter.Components;

/// <summary>Search and sort keys of the sortable lists, kept out of the pages so they can be unit-tested.</summary>
public static class ListRows
{
    /// <summary>Display name of a user; "deleted user" if the account no longer exists.</summary>
    public static string Person(BookingPerson? person, IStringLocalizer l) => person?.Display ?? l["Booking_DeletedUser"];

    /// <summary>Resource list: searches name, group and schedule.</summary>
    public static bool Matches(string? term, ResourceSummary r) => ListSearch.Matches(term, r.Name, r.Group, r.DefaultSchedule);

    /// <summary>Resources of a blocked time; one blocked with a number shows it, e.g. "Prusa MK4 (1 of 4)".</summary>
    public static string Resources(BlockedTimeSummary b, IStringLocalizer l) =>
        string.Join(", ", b.Resources.Select((name, i) => b.Instances[i] is { } n ? l["Blocked_ResourceInstances", name, n, b.Totals[i]].Value : name));

    /// <summary>Reason of a blocked time; the event name for blocked times of an event.</summary>
    public static string Reason(BlockedTimeSummary b) => b.Event?.Name ?? b.Reason;

    /// <summary>Blocked time list: searches resources, reason and creator.</summary>
    public static bool Matches(string? term, BlockedTimeSummary b, IStringLocalizer l) =>
        ListSearch.Matches(term, Resources(b, l), Reason(b), Person(b.CreatedBy, l));

    /// <summary>Event list: searches name, resources and responsible user.</summary>
    public static bool Matches(string? term, EventSummary e, IStringLocalizer l) =>
        ListSearch.Matches(term, e.LocalName(), EventFormat.Resources(e.Resources, l), Person(e.Responsible, l));

    /// <summary>Sort key of registered participants; events without registration sort first.</summary>
    public static int RegisteredKey(EventSummary e) => e.RegistrationEnabled ? e.Registered : -1;

    /// <summary>Sort key of the fee; free events count as 0.</summary>
    public static decimal FeeKey(EventSummary e) => e.Fee ?? 0m;

    /// <summary>Participant list: searches name and email.</summary>
    public static bool Matches(string? term, Participant p, IStringLocalizer l) => ListSearch.Matches(term, Person(p.User, l), p.Email);
}
