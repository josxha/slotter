using System.Security.Claims;
using Slotter.Data;

namespace Slotter.EventLog;

public sealed record EventActor(string? UserId, string Name)
{
    /// <summary>Actor from the signed-in principal; null for anonymous principals.</summary>
    public static EventActor? From(ClaimsPrincipal? principal)
    {
        var id = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var name = principal?.Identity?.Name;
        return id is null && name is null ? null : new EventActor(id, name ?? id!);
    }

    public static EventActor From(ApplicationUser user) => new(user.Id, user.UserName ?? user.Id);
}

/// <param name="Name">Display name at the time of the event; null for a deleted account.</param>
public sealed record EventSubject(string Type, string Id, string? Name)
{
    public static EventSubject User(ApplicationUser user) => new(SubjectTypes.User, user.Id, user.UserName ?? user.Id);

    /// <summary>A deleted account: its name is not stored, see <see cref="EventLogDeletionParticipant"/>.</summary>
    public static EventSubject DeletedUser(ApplicationUser user) => new(SubjectTypes.User, user.Id, null);
}

/// <summary>
/// Input for <see cref="IEventRecorder.RecordAsync"/>. <paramref name="RequestId"/> is the id shown on the error page;
/// set it only for events of a failed HTTP request.
/// </summary>
public sealed record EventRecord(
    EventLevel Level,
    EventCategory Category,
    string Type,
    EventActor? Actor = null,
    EventSubject? Subject = null,
    IReadOnlyDictionary<string, string>? Details = null,
    string? RequestId = null);
