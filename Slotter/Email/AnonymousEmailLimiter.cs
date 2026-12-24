namespace Slotter.Email;

/// <summary>Kinds of account emails that visitors can trigger without signing in.</summary>
public enum AnonymousEmailKind
{
    RegistrationAttempt,
    ConfirmationResend,
    PasswordReset,
}

/// <summary>
/// Allows at most one email per account, <see cref="AnonymousEmailKind"/> and <see cref="Window"/>, so that nobody can flood an
/// inbox through the account pages. State is kept in memory (decision 054): a restart allows one more email per account and kind.
/// </summary>
public sealed class AnonymousEmailLimiter(TimeProvider time)
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(1);

    /// <summary>Entries above which expired ones are removed, at most once per <see cref="Window"/>.</summary>
    internal const int PruneThreshold = 1000;

    private readonly Dictionary<(AnonymousEmailKind, string), DateTimeOffset> _sent = [];
    private readonly Lock _lock = new();
    private DateTimeOffset _nextPrune = DateTimeOffset.MinValue;

    /// <summary>Number of stored reservations, for tests.</summary>
    internal int Count
    {
        get
        {
            lock (_lock)
            {
                return _sent.Count;
            }
        }
    }

    /// <summary>
    /// Reserves the email of <paramref name="kind"/> for <paramref name="userId"/>: true if none was reserved within the last
    /// <see cref="Window"/>, false otherwise. Reserve before sending; a failed send still counts.
    /// </summary>
    public bool TryReserve(AnonymousEmailKind kind, string userId)
    {
        var now = time.GetUtcNow();
        lock (_lock)
        {
            if (_sent.TryGetValue((kind, userId), out var last) && now - last < Window)
            {
                return false;
            }

            if (_sent.Count > PruneThreshold && now >= _nextPrune)
            {
                _nextPrune = now + Window;
                foreach (var key in _sent.Where(e => now - e.Value >= Window).Select(e => e.Key).ToList())
                {
                    _sent.Remove(key);
                }
            }

            _sent[(kind, userId)] = now;
            return true;
        }
    }
}
