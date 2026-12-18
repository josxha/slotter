## Context

Event registrations store the payment mark as fields on the registration (paid flag, time, user). Bookings store a total computed from the price snapshot.

## Decisions

- **Common entity**: `Payment` with `BookingId` or `EventRegistrationId`, `Status` (Paid, NotPaid; later e.g. Pending, Failed), `At`, `ById`, `Provider` (null = manual). The current status is the latest entry. The registration payment mark is migrated into it (one entry per paid registration); its UI and behavior stay the same. Alternative: a flag on the booking like on registrations → no place for attempts, which #55 asks to prepare.
- **Permission**: "Book for others", the permission of staff who manage bookings for users. Alternative: new permission "Manage payments" → not requested; can be split later. Bookings of other users need "View bookings" to be found, as for changing and cancelling them.
- **Lists**: status is a projection of the latest payment entry; the filter is a query on it.
- **Re-registration**: a cancelled and re-registered registration gets a "not paid" entry if its latest entry is "paid", as the old mark was cleared.
- **Personal data**: anonymizing a booking or registration removes the acting user of its payment entries.

## Risks / Trade-offs

- [Migration of registration payment marks] → migration test with paid and unpaid registrations.
