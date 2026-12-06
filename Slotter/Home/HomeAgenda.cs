namespace Slotter.Home;

/// <summary>Kind of an agenda item.</summary>
public enum AgendaKind
{
    /// <summary>A booking of the user.</summary>
    Booking,

    /// <summary>An event the user is registered for.</summary>
    Registered,

    /// <summary>An event the user may register for.</summary>
    Open,
}

/// <param name="Detail">Resources of a booking, or null.</param>
/// <param name="FreePlaces">Free places of an event; null if unlimited or a booking.</param>
public sealed record AgendaItem(AgendaKind Kind, string Title, DateTime Start, DateTime End, string Link, string? Detail = null, int? FreePlaces = null);

public sealed record AgendaDay(DateOnly Date, IReadOnlyList<AgendaItem> Items);

/// <summary>Groups the home page agenda by day; free of EF Core and UI so it can be unit-tested.</summary>
public static class HomeAgenda
{
    /// <summary>Days shown: today and the next 27.</summary>
    public const int Days = 28;

    /// <summary>End of the shown period (exclusive) for <paramref name="now"/>.</summary>
    public static DateTime Until(DateTime now) => now.Date.AddDays(Days);

    /// <summary>
    /// Items of the period that have not ended, by day and start. An item that started before today is listed under today.
    /// </summary>
    public static List<AgendaDay> Build(IEnumerable<AgendaItem> items, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var until = Until(now);
        return items
            .Where(i => i.End > now && i.Start < until)
            .GroupBy(i => i.Start < now.Date ? today : DateOnly.FromDateTime(i.Start))
            .OrderBy(g => g.Key)
            .Select(g => new AgendaDay(g.Key, g.OrderBy(i => i.Start).ThenBy(i => i.Kind).ThenBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase).ToList()))
            .ToList();
    }
}
