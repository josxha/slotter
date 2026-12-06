using Microsoft.EntityFrameworkCore;
using Slotter.Bookings;

namespace Slotter.Data;

/// <summary>Shared user search for autocomplete fields.</summary>
public static class UserSearch
{
    public const int MinLength = 2;
    public const int MaxResults = 20;

    /// <summary>Lower-cased, trimmed term, or null if shorter than <see cref="MinLength"/>.</summary>
    public static string? NormalizeTerm(string? term)
    {
        term = (term ?? "").Trim().ToLowerInvariant();
        return term.Length < MinLength ? null : term;
    }

    /// <summary>
    /// Users whose user name, email or "first last" contains <paramref name="normalizedTerm"/>.
    /// Case-insensitive for all letters if the database has a UTF-8 locale (<c>lower()</c> folds only ASCII under <c>C</c>).
    /// </summary>
    public static IQueryable<ApplicationUser> Matching(this IQueryable<ApplicationUser> users, string normalizedTerm) =>
        users.Where(u => (u.UserName ?? "").ToLower().Contains(normalizedTerm)
                         || (u.Email ?? "").ToLower().Contains(normalizedTerm)
                         || ((u.FirstName ?? "") + " " + (u.LastName ?? "")).ToLower().Contains(normalizedTerm));

    /// <summary>Active (not deactivated) users matching <paramref name="normalizedTerm"/>, by user name, at most <see cref="MaxResults"/>.</summary>
    public static async Task<List<BookingPerson>> ActivePeopleAsync(ApplicationDbContext db, string normalizedTerm, CancellationToken ct)
    {
        var users = await db.Users.AsNoTracking()
            .Where(u => !u.IsDeactivated)
            .Matching(normalizedTerm)
            .OrderBy(u => u.UserName)
            .Take(MaxResults)
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName })
            .ToListAsync(ct);
        return users.Select(u => new BookingPerson(u.Id, u.UserName ?? u.Id, FullName(u.FirstName, u.LastName))).ToList();
    }

    /// <summary>The user <paramref name="userId"/> as <see cref="BookingPerson"/>; null if unknown.</summary>
    public static async Task<BookingPerson?> PersonAsync(ApplicationDbContext db, string userId, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName }).SingleOrDefaultAsync(ct);
        return u is null ? null : new BookingPerson(u.Id, u.UserName ?? u.Id, FullName(u.FirstName, u.LastName));
    }

    public static string? FullName(string? first, string? last) =>
        string.Join(' ', new[] { first, last }.Where(s => !string.IsNullOrWhiteSpace(s))) is { Length: > 0 } full ? full : null;
}
