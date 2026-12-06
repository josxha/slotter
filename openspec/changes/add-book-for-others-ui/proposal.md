## Why

Staff with "Book for others" can only change existing bookings of other users. The service already accepts new bookings for another user, but the booking page always books for the signed-in user, so staff book in their own name or not at all.

## What Changes

- The booking page shows a field "Book for" to holders of "Book for others" and administrators. It searches active users by name, user name or email. Empty means the signed-in user.
- Choosing a user starts the booking again from the resources: resources, option values, opening hours and free start times follow that user's access and roles. With "Book without access", all resources are offered.
- After saving, staff without "View bookings" go to the calendar, because they cannot open bookings of other users.
- Holders of only "Book for others" still do not see the booking page.

## Capabilities

### Modified Capabilities

- `booking-ui`: choose the user on the booking page.

## Impact

- `BookingService`: `SearchBookingUsersAsync`, `forUserId` on `GetFreeStartsAsync` and `GetFreeResourcesAsync`. `UserSearch.ActivePeopleAsync` is shared with the event form.
- `BookingWizard.razor`, `Book.razor`; resource strings `Book_For`, `Book_ForHelp`.
- Docs: `docs/features/bookings.md`.
