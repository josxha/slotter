# Proposal

## Why

Resources, options, opening hours and booking permissions exist, but nobody can book. The rule check `ResourceService.CheckBookingAsync` has no caller, and nothing prevents two users from booking the same machine at the same time.

## What Changes

- **Bookings**: a signed-in user books one or more resources for one interval. Each resource of the booking has its own option values (e.g. "Material: PLA") and price. A booking has an optional note. All resources are booked or none.
- **Conflict check**: a resource is booked at most as often at the same time as it has instances. Adjacent bookings (end = start) do not overlap. Bookings cannot start in the past.
- **Terms of use**: if an instance URL for terms of use is configured, the user accepts them for each booking.
- **Confirmation email** to the user the booking is for, with resources, interval, option values, price and note.
- **Reminder email** before the start. The lead time is configured per instance; the user can switch the reminder off per booking.
- **Booking page** `/book` with resource selection, date, start and end on the slot grid, options per resource, live rule check and price; **booking details page** `/bookings/{id}` as target of the emails.
- Deleting a resource deletes its bookings. Deleting an account deletes or keeps the user's bookings, as chosen in the delete dialog.
- Out of scope: viewing bookings in a calendar, changing and cancelling bookings, the user selection for booking for others (the service already accepts a target user), recurring bookings, participants, end reminders, calendar attachments (ICS).

## Capabilities

### New Capabilities
- `bookings`: Booking data, creation with rule and conflict check, terms of use, price, events, deletion with resources and accounts.
- `booking-emails`: Confirmation and reminder emails.
- `booking-ui`: Booking page, booking details page, navigation entry.

### Modified Capabilities
- `resources`: Deleting a resource also deletes its bookings.
- `resource-management-ui`: The delete dialog states that bookings are deleted.

## Impact

- New `Slotter/Bookings`: entities, `BookingService`, `BookingConflicts` (pure), reminder background service, deletion participant.
- Migration: tables `Bookings`, `BookingItems`, `BookingItemValues`.
- `Slotter/Email`: email types `BookingConfirmation`, `BookingReminder`; resx templates en/de.
- New configuration section `Bookings` (`TermsUrl`, `ReminderLeadMinutes`).
- Pages under `Components/Pages/Bookings`, `NavMenu`, resx en/de.
- Docs: new `docs/user-guide/bookings.md`, `docs/operations/configuration.md` (section `Bookings`), decision log.
