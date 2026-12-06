## 1. Service

- [x] 1.1 `HomeAgenda.Build` groups by day within 4 weeks; verified by `HomeAgendaTests`
- [x] 1.2 `HomeService` combines bookings, registered and open events; verified by `HomeServiceTests.Agenda_lists_own_bookings_registrations_and_open_events`
- [x] 1.3 `EventRegistrationService.GetPublicUpcomingAsync` for visitors; verified by `HomeServiceTests.Visitors_see_upcoming_events_open_to_all_signed_in_users`

## 2. UI

- [x] 2.1 Action buttons for signed-in users and visitors; verified by `HomePageTests.Actions_follow_sign_in_and_permissions`; the return after sign-in uses the existing `ReturnUrl` of the login page
- [x] 2.2 Agenda and upcoming events with announcements; look checked in the browser
- [x] 2.3 Strings in English and German

## 3. Docs

- [x] 3.1 `docs/features/home.md`, `docs/features/index.md`, card on `docs/index.md`, `README.md`
