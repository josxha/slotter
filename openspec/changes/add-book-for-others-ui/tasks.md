## 1. Service

- [x] 1.1 `forUserId` on free start times and free resources; verified by `BookingServiceTests.Free_starts_and_resources_for_another_user_follow_that_users_access_and_schedules`
- [x] 1.2 `SearchBookingUsersAsync` with shared `UserSearch.ActivePeopleAsync`; verified by `BookingServiceTests.Users_to_book_for_are_found_only_with_book_for_others` and the event service tests

## 2. UI

- [x] 2.1 "Book for" field in the booking wizard, reset on change, user id passed to all service calls; verified manually in the browser
- [x] 2.2 After saving for another user without "View bookings", go to the calendar; verified manually

## 3. Docs

- [x] 3.1 `docs/features/bookings.md` describes booking for another user
