using Slotter.Payments;

namespace Slotter.Tests.Payments;

public sealed class PaymentConfirmationTests
{
    private static readonly DateTime Saved = new(2027, 1, 4, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Deadline_is_saving_time_plus_duration()
    {
        Assert.Equal(Saved.AddDays(1), PaymentConfirmation.Deadline(Saved, Saved.AddDays(4), TimeSpan.FromHours(24)));
    }

    [Fact]
    public void Deadline_is_never_after_the_start_nor_before_saving()
    {
        Assert.Equal(Saved.AddHours(3), PaymentConfirmation.Deadline(Saved, Saved.AddHours(3), TimeSpan.FromHours(24)));
        Assert.Equal(Saved, PaymentConfirmation.Deadline(Saved, Saved.AddHours(-1), TimeSpan.FromHours(24)));
    }

    [Fact]
    public void Awaiting_and_expired()
    {
        Assert.True(PaymentConfirmation.IsAwaiting(null, null, Saved));
        Assert.False(PaymentConfirmation.IsAwaiting(null, Saved, Saved));
        Assert.False(PaymentConfirmation.IsAwaiting(Saved, null, Saved));
        Assert.False(PaymentConfirmation.IsAwaiting(null, null, null));

        Assert.True(PaymentConfirmation.Expired(Saved.AddMinutes(1), null, null, Saved));
        Assert.False(PaymentConfirmation.Expired(Saved.AddMinutes(1), "staff", null, Saved));
        Assert.False(PaymentConfirmation.Expired(Saved.AddMinutes(-1), null, null, Saved));
        Assert.False(PaymentConfirmation.Expired(Saved.AddMinutes(1), null, Saved, Saved));
        Assert.False(PaymentConfirmation.Expired(null, null, null, Saved));
    }

    [Fact]
    public void Confirmed_when_saved_without_amount_or_when_paid()
    {
        Assert.True(PaymentConfirmation.ConfirmedWhenSaved(0m, PaymentState.None));
        Assert.True(PaymentConfirmation.ConfirmedWhenSaved(12m, new PaymentState(PaymentStatus.Paid, 12m, 0m, 0m)));
        Assert.False(PaymentConfirmation.ConfirmedWhenSaved(12m, new PaymentState(PaymentStatus.NotPaid, 8m, 0m, 4m)));
    }
}
