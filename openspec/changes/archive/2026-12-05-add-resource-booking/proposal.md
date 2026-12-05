# Proposal

## Why

Resources, options, opening hours and booking permissions exist, but nobody can book. The rule check `ResourceService.CheckBookingAsync` has no caller, and nothing prevents two users from booking the same machine at the same time.

## What Changes

- **Bookings**: a signed-in user books one or more resources for one interval. Each resource of the booking has its own option values (e.g. "Material: PLA") and price. A booking has an optional note. All resources are booked or none.
- **Conflict check**: a resource is booked at most as often at the same time as it has instances. Adjacent bookings (end = start) do not overlap. Bookings cannot start in the past.
- **Booking attributes**: operators define fields in configuration (text, checkbox, selection; required or not; optional link), e.g. "I accept the terms of use" as required checkbox linking to the rules, or "Paid via" as required selection. Values are stored with the booking.
- **Confirmation email** to the user the booking is for, with resources, interval, option values, price, note and attribute values.
- **Reminder email** before the start. The lead time is configured per instance; the user can switch the reminder off per booking.
- **Cancel**: the user cancels an own booking until a deadline before the start, set per resource (default 1440 minutes; empty = users cannot cancel). Staff with "book for others" and administrators cancel bookings of others until the end. Cancelled bookings stay visible as cancelled and free the resource.
- **Change**: only holders of "book for others" change bookings of other users (interval, resources, options, note, attributes). Own bookings cannot be changed; users cancel and book again.
- **Emails** on change and cancellation.
- **My bookings** page `/bookings` (upcoming, and made for others).
- **Booking page** `/book` with resource selection, date, start and end on the slot grid, options per resource, live rule check and price; **booking details page** `/bookings/{id}` as target of the emails.
- Deleting a resource deletes its bookings. Deleting an account deletes or keeps the user's bookings, as chosen in the delete dialog.
- Out of scope: viewing bookings in a calendar, the user selection for booking for others (the service already accepts a target user), recurring bookings, participants, end reminders, calendar attachments (ICS).

## Capabilities

### New Capabilities
- `bookings`: Booking data, creation with rule and conflict check, price, cancel, change, events, deletion with resources and accounts.
- `booking-attributes`: Configurable fields asked when booking.
- `booking-emails`: Confirmation, reminder, change and cancellation emails.
- `booking-ui`: Booking page, details page with cancel and edit, my bookings, navigation entries.

### Modified Capabilities
- `resources`: Deleting a resource also deletes its bookings; new cancellation deadline per resource.
- `resource-management-ui`: The delete dialog states that bookings are deleted; the form has the cancellation deadline.

## Impact

- New `Slotter/Bookings`: entities, `BookingService`, `BookingConflicts` (pure), reminder background service, deletion participant.
- Migration: column `Resources.CancellationDeadlineMinutes`, tables `Bookings`, `BookingItems`, `BookingItemValues`, `BookingAttributeValues`.
- `Slotter/Email`: email types `BookingConfirmation`, `BookingReminder`, `BookingChanged`, `BookingCancelled`; resx templates en/de.
- New configuration section `Bookings` (`ReminderLeadMinutes`, `Attributes`).
- Pages under `Components/Pages/Bookings`, `NavMenu`, resx en/de.
- Docs: new `docs/user-guide/bookings.md`, `docs/operations/configuration.md` (section `Bookings`), decision log.
