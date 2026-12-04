using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Users;

/// <summary>A custom attribute as shown to the account owner.</summary>
public sealed record OwnAttribute(UserAttributeDefinition Definition, string? Value, bool Editable);

/// <summary>Custom attributes the users edit themselves: profile page and registration.</summary>
public sealed class UserProfileService(IDbContextFactory<ApplicationDbContext> dbFactory, UserAttributeCatalog catalog, IEventRecorder events)
{
    /// <summary>Attributes editable at registration (new local account, no source).</summary>
    public IReadOnlyList<UserAttributeDefinition> RegistrationAttributes =>
        catalog.Definitions.Where(d => catalog.IsEditableByUser(LoginMethod.Password, d)).ToList();

    public async Task<IReadOnlyList<OwnAttribute>> GetOwnAttributesAsync(ApplicationUser user, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var values = await UserAttributeStore.GetAsync(db, catalog, user.Id, ct);
        return catalog.Definitions
            .Select(d => new OwnAttribute(d, values.GetValueOrDefault(d.Key), catalog.IsEditableByUser(user.LoginMethod, d)))
            .ToList();
    }

    /// <summary>Field errors for values entered at registration; required applies to every registration attribute.</summary>
    public IReadOnlyList<UserIssue> ValidateRegistration(IReadOnlyDictionary<string, string?> values) =>
        Validate(LoginMethod.Password, values, partial: false);

    /// <summary>Stores registration values of a just created account. Recorded as part of <c>AccountCreated</c>, not separately.</summary>
    public async Task<UserResult> SaveRegistrationAsync(ApplicationUser user, IReadOnlyDictionary<string, string?> values, CancellationToken ct = default) =>
        await SaveAsync(user, values, record: false, partial: false, ct);

    /// <summary>Changes the own values of attributes editable by the user and records <c>AccountChanged</c> with the user as actor.</summary>
    public Task<UserResult> UpdateOwnAttributesAsync(ApplicationUser user, IReadOnlyDictionary<string, string?> values, CancellationToken ct = default) =>
        SaveAsync(user, values, record: true, partial: true, ct);

    private async Task<UserResult> SaveAsync(ApplicationUser user, IReadOnlyDictionary<string, string?> values, bool record, bool partial,
        CancellationToken ct)
    {
        if (Validate(user.LoginMethod, values, partial) is { Count: > 0 } issues)
        {
            return new UserResult(issues);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var changed = await UserAttributeStore.ApplyAsync(db, user.Id, values, ct);
        if (changed.Count == 0)
        {
            return UserResult.Ok(user.Id);
        }

        await db.SaveChangesAsync(ct);
        if (record)
        {
            await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Authentication, EventTypes.Authentication.AccountChanged,
                EventActor.From(user), EventSubject.User(user),
                new Dictionary<string, string> { [EventDetailKeys.Fields] = string.Join(", ", changed.Select(UserFields.Attribute)) }));
        }

        return UserResult.Ok(user.Id);
    }

    private List<UserIssue> Validate(LoginMethod method, IReadOnlyDictionary<string, string?> values, bool partial)
    {
        var issues = values.Keys
            .Where(k => catalog.Find(k) is { } d && !catalog.IsEditableByUser(method, d))
            .Select(k => new UserIssue(UserIssueCodes.AttributeReadOnly, UserFields.Attribute(k)))
            .ToList();
        var required = catalog.Definitions.Where(d => d.Required && catalog.IsEditableByUser(method, d)).Select(d => d.Key);
        issues.AddRange(UserAttributeStore.Validate(catalog, values, required, partial));
        return issues;
    }
}
