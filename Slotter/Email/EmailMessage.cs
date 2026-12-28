using Slotter.Data;

namespace Slotter.Email;

/// <param name="User">The account the address belongs to, if any. Used to name the recipient in the event log.</param>
public sealed record EmailRecipient(string Address, string? DisplayName = null, ApplicationUser? User = null)
{
    public static EmailRecipient For(ApplicationUser user, string address)
    {
        var name = string.Join(' ', new[] { user.FirstName, user.LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return new EmailRecipient(address, name.Length > 0 ? name : null, user);
    }
}

/// <param name="Type">One of <see cref="EmailTypes"/>; used for logging and the event log.</param>
public sealed record EmailMessage(EmailRecipient To, string Type, string Subject, string HtmlBody, string TextBody);

/// <summary>Email types. Templates use resx keys <c>Email_{Type}_Subject</c>, <c>_Body</c> and <c>_Action</c>.</summary>
public static class EmailTypes
{
    public const string ConfirmEmail = "ConfirmEmail";
    public const string PasswordReset = "PasswordReset";
    public const string PasswordResetCode = "PasswordResetCode";
    public const string Invitation = "Invitation";
    public const string RegistrationAttempt = "RegistrationAttempt";
    public const string BookingConfirmation = "BookingConfirmation";
    public const string BookingReminder = "BookingReminder";
    public const string BookingChanged = "BookingChanged";
    public const string BookingCancelled = "BookingCancelled";
    public const string BookingConfirmed = "BookingConfirmed";
    public const string BookingPaymentExpired = "BookingPaymentExpired";
    public const string EventAssigned = "EventAssigned";
    public const string EventCancelled = "EventCancelled";
    public const string EventRegistered = "EventRegistered";
    public const string EventRegistrationNotice = "EventRegistrationNotice";
    public const string EventRegistrationCancelledNotice = "EventRegistrationCancelledNotice";
    public const string EventRegistrationRemoved = "EventRegistrationRemoved";
    public const string EventRegistrationEventCancelled = "EventRegistrationEventCancelled";
    public const string EventReminder = "EventReminder";
    public const string EventRegistrationConfirmed = "EventRegistrationConfirmed";
    public const string EventRegistrationPaymentExpired = "EventRegistrationPaymentExpired";
    public const string WaitingListJoined = "WaitingListJoined";
    public const string WaitingListPlaceFree = "WaitingListPlaceFree";
    public const string WaitingListEnded = "WaitingListEnded";
    public const string WaitingListRemoved = "WaitingListRemoved";
    public const string Announcement = "Announcement";
}
