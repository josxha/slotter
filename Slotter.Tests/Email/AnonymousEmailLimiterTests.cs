using Slotter.Email;
using static Slotter.Tests.Authorization.AccessControlFixture;

namespace Slotter.Tests.Email;

public sealed class AnonymousEmailLimiterTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly AnonymousEmailLimiter _limiter;

    public AnonymousEmailLimiterTests() => _limiter = new AnonymousEmailLimiter(_time);

    [Fact]
    public void Second_email_within_the_hour_is_refused()
    {
        Assert.True(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "u1"));
        _time.Advance(TimeSpan.FromMinutes(59));

        Assert.False(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "u1"));
    }

    [Fact]
    public void Email_an_hour_after_the_last_one_is_allowed()
    {
        Assert.True(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "u1"));
        _time.Advance(TimeSpan.FromMinutes(30));
        Assert.False(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "u1"));
        _time.Advance(TimeSpan.FromMinutes(30));

        Assert.True(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "u1"));
        _time.Advance(TimeSpan.FromMinutes(59));
        Assert.False(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "u1"));
    }

    [Fact]
    public void Accounts_and_kinds_are_limited_separately()
    {
        Assert.True(_limiter.TryReserve(AnonymousEmailKind.RegistrationAttempt, "u1"));

        Assert.True(_limiter.TryReserve(AnonymousEmailKind.RegistrationAttempt, "u2"));
        Assert.True(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "u1"));
        Assert.True(_limiter.TryReserve(AnonymousEmailKind.ConfirmationResend, "u1"));
    }

    [Fact]
    public void Parallel_requests_reserve_once()
    {
        var granted = 0;
        Parallel.For(0, 64, _ =>
        {
            if (_limiter.TryReserve(AnonymousEmailKind.RegistrationAttempt, "u1"))
            {
                Interlocked.Increment(ref granted);
            }
        });

        Assert.Equal(1, granted);
    }

    [Fact]
    public void Expired_entries_are_pruned_without_losing_current_ones()
    {
        Assert.True(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "kept"));
        _time.Advance(TimeSpan.FromMinutes(59));
        for (var i = 0; i < 1001; i++)
        {
            Assert.True(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, $"old{i}"));
        }

        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.True(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "new"));

        Assert.True(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "kept"));
        Assert.False(_limiter.TryReserve(AnonymousEmailKind.PasswordReset, "old0"));
    }
}
