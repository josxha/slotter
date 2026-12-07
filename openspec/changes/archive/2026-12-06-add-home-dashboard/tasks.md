## 1. Service

- [x] 1.1 `HomeAgenda.Build` groups by day within 4 weeks; verified by `HomeAgendaTests`
- [x] 1.2 `HomeService` combines bookings, registered and open events; verified by `HomeServiceTests` (`Agenda_lists_own_bookings_registrations_and_open_events`, `Running_events_are_not_open_and_full_events_show_no_free_places`, `Responsible_user_sees_the_event_once_as_booking`, `Bookings_of_other_users_are_not_listed`)
- [x] 1.3 `EventRegistrationService.GetPublicUpcomingAsync` for visitors; verified by `HomeServiceTests.Visitors_see_upcoming_events_open_to_all_signed_in_users`

## 2. UI

- [x] 2.1 Action buttons for signed-in users and visitors; verified by `HomePageTests.Actions_follow_sign_in_and_permissions`; the return after sign-in uses the existing `ReturnUrl` of the login page
- [x] 2.2 Agenda and upcoming events with announcements; look checked in the browser
- [x] 2.3 Strings in English and German; verified by `HomePageTests.Texts_are_german_for_a_german_browser`
- [x] 2.4 Time ranges of agenda items (other day, midnight as 00:00); verified by `HomeAgendaTests.Times_show_the_date_only_for_other_days`

## 3. Docs

- [x] 3.1 `docs/features/home.md`, `docs/features/index.md`, card on `docs/index.md`, `README.md`
