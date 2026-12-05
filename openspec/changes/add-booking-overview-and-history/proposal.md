# Proposal

## Why

Staff find bookings of other users only through the tab "made for others" or a link. Nobody can list all bookings, and access to bookings of others is tied to "book for others", which is a booking right, not a viewing right. A changed booking shows only who changed it last, not what was changed.

## What Changes

- **New permission "View bookings"**: list all bookings and open their details. Without it, a user sees only bookings that are for them, also not bookings they made for others. Bookings without personal data will be visible to everyone in the resource calendar of a later change.
- **BREAKING** "Book for others" no longer grants viewing bookings of others. Staff roles need both permissions to find and change bookings.
- **My bookings** loses the tab "made for others". Holders of "View bookings" get a tab "All bookings" with filters for period, resource, user and cancelled bookings.
- **Booking history**: every booking keeps a list of changes (created, changed, cancelled, resource deleted) with time, acting user and the changed fields. The details page lists it; selecting an entry shows the old and new values as a line diff (removed in red, added in green).
- Out of scope: resource calendar, export of the list.

## Capabilities

### New Capabilities

### Modified Capabilities
- `bookings`: Permission "View bookings"; who may see a booking; booking history.
- `booking-ui`: My bookings without "made for others", tab "All bookings"; details page visibility and history.

## Impact

- `Permissions.ViewBookings` with resx; `BookingService` visibility rule, `GetAllAsync` with filters.
- New table `BookingChanges`, migration `AddBookingChanges`; entries written by create, change, cancel and resource deletion; the foreign key clears the acting user when the account is deleted.
- Pages `MyBookings.razor`, `BookingDetailsPage.razor`; resx en/de.
- Docs: user guide bookings and roles.
