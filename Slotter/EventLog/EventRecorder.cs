using Microsoft.EntityFrameworkCore;
using Slotter.Data;

namespace Slotter.EventLog;

public interface IEventRecorder
{
    /// <summary>
    /// Stores an event and writes it to the technical log. Never throws except on cancellation.
    /// Call after the operation committed: the event is written through its own database context.
    /// </summary>
    Task RecordAsync(EventRecord record, CancellationToken ct = default);
}

public sealed class EventRecorder(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    TimeProvider time,
    ILogger<EventRecorder> logger) : IEventRecorder
{
    public async Task RecordAsync(EventRecord record, CancellationToken ct = default)
    {
        var entry = new EventLogEntry
        {
            OccurredAt = time.GetUtcNow().UtcDateTime,
            Level = record.Level,
            Category = record.Category,
            Type = record.Type,
            ActorUserId = record.Actor?.UserId,
            ActorName = Truncate(record.Actor?.Name, EventLogEntry.NameMaxLength),
            SubjectType = record.Subject?.Type,
            SubjectId = record.Subject?.Id,
            SubjectName = Truncate(record.Subject?.Name, EventLogEntry.NameMaxLength),
            // Values may come from anonymous input (entered user name), so every value is bounded.
            Details = record.Details?.ToDictionary(d => d.Key, d => Truncate(d.Value, EventLogEntry.DetailValueMaxLength)!) ?? [],
            RequestId = Truncate(record.RequestId, EventLogEntry.RequestIdMaxLength),
        };

        Mirror(entry);

        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            // Events are recorded while a restore runs, e.g. the restore's own events and failed sign-ins. A single insert
            // needs no serialization, so it does not wait for the write lock that a restore holds.
            db.IgnoreMaintenance = true;
            db.SkipWriteLock = true;
            db.EventLogEntries.Add(entry);
            await db.SaveChangesAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not store event {Category}.{Type}.", entry.Category, entry.Type);
        }
    }

    private void Mirror(EventLogEntry e)
    {
        var level = e.Level switch
        {
            EventLevel.Error => LogLevel.Error,
            EventLevel.Warning => LogLevel.Warning,
            _ => LogLevel.Information,
        };
        logger.Log(level, "Event {Category}.{Type} by {Actor} on {SubjectType} {Subject}: {@Details}",
            e.Category, e.Type, e.ActorName, e.SubjectType, e.SubjectName, e.Details);
    }

    private static string? Truncate(string? value, int max) => value is { Length: > 0 } && value.Length > max ? value[..max] : value;
}
