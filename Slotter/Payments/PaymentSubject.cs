namespace Slotter.Payments;

/// <summary>A booking or an event registration that is paid; exactly one id is set.</summary>
public readonly record struct PaymentSubject(int? BookingId, int? RegistrationId)
{
    public static PaymentSubject Booking(int id) => new(id, null);

    public static PaymentSubject Registration(int id) => new(null, id);
}
