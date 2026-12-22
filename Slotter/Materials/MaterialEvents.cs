using System.Globalization;
using System.Security.Claims;
using Slotter.EventLog;

namespace Slotter.Materials;

/// <summary>Records material events; values are culture-independent.</summary>
internal static class MaterialEvents
{
    public static string Quantity(decimal quantity, MaterialUnit unit) =>
        $"{quantity.ToString("0.###", CultureInfo.InvariantCulture)} {Symbol(unit)}";

    /// <summary>E.g. "2 × Acrylic glass 3 mm, 1.5 m × Cable"; the event log shows it in every language.</summary>
    public static string Lines(IEnumerable<MaterialSaleLine> lines) =>
        string.Join(", ", lines.Select(l => $"{Quantity(l.Quantity, l.Unit).TrimEnd()} × {l.MaterialName}"));

    public static Task RecordAsync(IEventRecorder events, ClaimsPrincipal actor, string type, EventSubject subject,
        Dictionary<string, string>? details, CancellationToken ct) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Materials, type, EventActor.From(actor), subject, details), ct);

    public static EventSubject Subject(Material material) => new(SubjectTypes.Material, Id(material.Id), material.Name);

    public static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    /// <summary>Symbol of a measured unit; empty for pieces and sheets.</summary>
    private static string Symbol(MaterialUnit unit) => unit switch
    {
        MaterialUnit.Metre => "m",
        MaterialUnit.SquareMetre => "m²",
        MaterialUnit.Kilogram => "kg",
        MaterialUnit.Gram => "g",
        MaterialUnit.Litre => "l",
        MaterialUnit.Millilitre => "ml",
        _ => "",
    };
}
