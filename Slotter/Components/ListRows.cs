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

    public static string Resources(BlockedTimeSummary b) => string.Join(", ", b.Resources);

    /// <summary>Reason of a blocked time; the event name for blocked times of an event.</summary>
    public static string Reason(BlockedTimeSummary b) => b.Event?.Name ?? b.Reason;

    /// <summary>Selected instances of a blocked time per resource, e.g. "Prusa MK4: 1, 3"; empty without selected instances.</summary>
    public static string SelectedInstances(BlockedTimeSummary b) =>
        string.Join("; ", b.Selected.GroupBy(i => i.ResourceId).Select(g =>
        {
            var index = b.ResourceIds.ToList().IndexOf(g.Key);
            var resource = index >= 0 ? b.Resources[index] : "";
            return $"{resource}: {string.Join(", ", g.Select(i => i.Name))}";
        }));

    /// <summary>Blocked time list: searches resources, selected instances, reason and creator.</summary>
    public static bool Matches(string? term, BlockedTimeSummary b, IStringLocalizer l) =>
        ListSearch.Matches(term, Resources(b), SelectedInstances(b), Reason(b), Person(b.CreatedBy, l));

    /// <summary>Sort key of blocked instances; selected instances count by their number, "all instances" sorts after any number.</summary>
    public static int InstancesKey(BlockedTimeSummary b) => b.Selected.Count > 0 ? b.Selected.Count : b.Instances ?? int.MaxValue;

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
