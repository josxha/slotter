## Why

Staff with "Book for others" can only change existing bookings of other users. The service already accepts new bookings for another user, but the booking page always books for the signed-in user, so staff book in their own name or not at all.

## What Changes

- The booking page shows a required field "Book for" to holders of "Book for others" and administrators, with a button "For me". The resources appear only after a user is chosen, so staff do not book in their own name by mistake. It searches active users by name, user name or email. Email search stays on, because staff often know a member only by email and the field is limited to holders of "Book for others".
- Choosing a user starts the booking again from the resources: resources, option values, opening hours and free start times follow that user's access and roles. With "Book without access", all resources are offered.
- After saving, staff without "View bookings" go to the calendar, because they cannot open bookings of other users.
- A new booking for another user is rejected when that account is deactivated.
- Holders of only "Book for others" still do not see the booking page.

## Capabilities

### Modified Capabilities

- `booking-ui`: choose the user on the booking page; resource selection and "any" follow the user the booking is for.

## Impact

- `BookingService`: `SearchBookingUsersAsync`, `GetSelfAsync`, `forUserId` on `GetFreeStartsAsync` and `GetFreeResourcesAsync`. `UserSearch.ActivePeopleAsync` is shared with the event form.
- `BookingWizard.razor`, `Book.razor`; resource strings `Book_For`, `Book_ForHelp`, `Book_ForMe`, `Book_ForRequired`.
- Docs: `docs/features/bookings.md`.
