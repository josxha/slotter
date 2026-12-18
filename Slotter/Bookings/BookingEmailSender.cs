using System.Globalization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Slotter.BlockedTimes;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.Email;
using Slotter.Localization;
using Slotter.Resources;

namespace Slotter.Bookings;

/// <summary>
/// Confirmation, change, cancellation and reminder emails to the user a booking is for. Rendered in <see cref="Booking.Culture"/>;
/// the link to the details page is based on <see cref="AppOptions.PublicUrl"/>. Returns false if nothing was sent; renders nothing
/// while email is disabled.
/// </summary>
public sealed class BookingEmailSender(
    IEmailService email,
    EmailTemplateRenderer renderer,
    IStringLocalizer<AppStrings> localizer,
    IOptionsMonitor<AppOptions> app,
    IOptionsMonitor<EmailOptions> emailOptions)
{
    /// <param name="booking">With items, values, attributes and field values.</param>
    /// <param name="actedBy">Display name of the user who booked, changed or cancelled, if not the recipient.</param>
    /// <param name="blockedTime">The blocked time that caused a cancellation, if any.</param>
    public async Task<bool> SendAsync(string type, Booking booking, ApplicationUser recipient, string? actedBy,
        BlockedTimeCause? blockedTime = null, CancellationToken ct = default)
    {
        if (!emailOptions.CurrentValue.Enabled || string.IsNullOrWhiteSpace(recipient.Email))
        {
            return false;
        }

        EmailMessage message;
        var (culture, uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureOf(booking);
            var to = EmailRecipient.For(recipient, recipient.Email);
            var values = new Dictionary<string, string>
            {
                ["UserName"] = to.DisplayName ?? recipient.UserName ?? recipient.Email,
                ["Interval"] = BookingFormat.Interval(booking.Start, booking.End),
                ["Details"] = Details(type, booking, actedBy, blockedTime),
            };
            var link = app.CurrentValue.Link($"bookings/{booking.Id.ToString(CultureInfo.InvariantCulture)}");
            message = renderer.Render(to, type, values, link);
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }

        return await email.SendAsync(message, ct);
    }

    /// <summary>One line per field: interval, resources, total, note, attributes, acting user, blocked time.</summary>
    private string Details(string type, Booking booking, string? actedBy, BlockedTimeCause? blockedTime)
    {
        var lines = new List<string>
        {
            $"{localizer["Booking_Field_Interval"]}: {BookingFormat.Interval(booking.Start, booking.End)}",
            $"{localizer["Booking_Field_Resources"]}: {string.Join(", ", booking.Items.Select(BookingFormat.Item))}",
            $"{localizer["Booking_Field_Total"]}: {CurrencyFormat.Format(booking.Total, app.CurrentValue.Currency)}",
        };
        if (!string.IsNullOrWhiteSpace(booking.Note))
        {
            lines.Add($"{localizer["Booking_Field_Note"]}: {booking.Note}");
        }

        lines.AddRange(booking.Attributes.Select(a => $"{a.Label}: {BookingFormat.Attribute(a, localizer)}"));
        lines.AddRange(BookingFieldRules.Lines(booking.FieldValues.Where(v => v.Phase == BookingFieldPhase.Booking), localizer));
        if (actedBy is not null)
        {
            lines.Add($"{localizer[$"Email_{type}_ActedBy"]}: {actedBy}");
        }

        if (blockedTime is not null)
        {
            lines.Add($"{localizer["Email_BlockedTime"]}: {BlockedTimeFormat.Period(blockedTime.Start, blockedTime.End, localizer)}, {blockedTime.Reason}");
        }

        return string.Join("\n", lines);
    }

    private static CultureInfo CultureOf(Booking booking) =>
        LocalizationExtensions.SupportedCultures.Contains(booking.Culture)
            ? CultureInfo.GetCultureInfo(booking.Culture)
            : CultureInfo.GetCultureInfo(LocalizationExtensions.DefaultCulture);
}
