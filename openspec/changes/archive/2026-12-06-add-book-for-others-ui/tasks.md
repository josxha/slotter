## 1. Service

- [x] 1.1 `forUserId` on free start times and free resources; verified by `BookingServiceTests.Free_starts_and_resources_for_another_user_follow_that_users_access_and_schedules`
- [x] 1.2 `SearchBookingUsersAsync` with shared `UserSearch.ActivePeopleAsync`; verified by `BookingServiceTests.Users_to_book_for_are_found_only_with_book_for_others` and the event service tests
- [x] 1.3 "Book without access" offers all resources for another user; verified by `BookingServiceTests.Book_without_access_offers_free_starts_for_a_user_without_access`
- [x] 1.4 Reject new bookings for deactivated users; verified by `BookingServiceTests.New_booking_for_a_deactivated_user_is_rejected`

## 2. UI

- [x] 2.1 "Book for" field in the booking wizard, reset on change with the preselection applied again, user id passed to all service calls; visibility verified by `BookForFieldTests`
- [x] 2.3 "Book for" required with button "For me"; resources only after a user is chosen; initial state verified by `BookForFieldTests` (including the hint for a calendar link) and `BookingServiceTests.For_me_is_the_signed_in_user`; "For me", clearing and the preselection after the choice verified manually in the browser
- [x] 2.2 After saving for another user without "View bookings", go to the calendar (authorization check in `Book.razor`); verified manually in the browser

## 3. Docs

- [x] 3.1 `docs/features/bookings.md` describes booking for another user
