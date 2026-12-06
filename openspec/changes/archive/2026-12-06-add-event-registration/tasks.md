## 1. Domain and data

- [x] 1.1 Entities and migration `AddEventRegistration` (D2) (verified by every database test, which applies all migrations)
- [x] 1.2 Event questions mapped to booking attribute definitions, validated by `BookingAttributeRules` (D4) (verified by `EventRegistrationServiceTests.Answers_are_checked_and_stored_with_their_labels`, `Registration_settings_are_validated`)
- [x] 1.3 `EventRegistrationRules`: view, register with reason, cancel own, remove, mark completed (D5) (verified by `EventRegistrationRulesTests`)

## 2. Services

- [x] 2.1 Event save: registration settings, roles, completion role check (`CanPassOn`, no Administrator), questions, places ≥ registrations, registration not turned off with participants, history fields (verified by `EventRegistrationServiceTests.Registration_settings_are_validated`, `Completion_role_needs_the_actors_permissions_and_is_not_the_administrator_role`, `Places_not_below_registrations_and_registration_not_turned_off_with_participants`, `EventServiceTests` history tests)
- [x] 2.2 `EventRegistrationService`: register (serialized, D3), cancel own, remove with reason, mark paid, mark completed with role, overview and participants (verified by `EventRegistrationServiceTests`, including `Concurrent_registrations_for_the_last_place`)
- [x] 2.3 Event cancel cancels registrations; delete removes them; move schedules reminders again (verified by `EventRegistrationServiceTests.Event_cancelled_cancels_registrations_with_the_reason`, `Event_moved_notifies_participants_and_schedules_the_reminder_again`)
- [x] 2.4 Registration emails (D9) with resx en/de (verified by `EventRegistrationServiceTests` with the test email sink)
- [x] 2.5 Registration reminders in `BookingReminderService` (D7) (verified by `EventRegistrationServiceTests.Registration_reminder_in_the_registration_language`, `Event_moved_notifies_participants_and_schedules_the_reminder_again`)
- [x] 2.6 Event log types and resx templates for registration created, cancelled, completed (verified by `EventRegistrationServiceTests`)
- [x] 2.7 Role deletion check for events (D10) and account deletion through foreign keys (D11) (verified by `EventRegistrationServiceTests.Role_used_by_an_upcoming_event_cannot_be_deleted`, `Deleting_the_participant_account_deletes_the_registration`)
- [x] 2.8 Completion re-checks the completion role's current permissions (verified by `EventRegistrationServiceTests.Completing_needs_the_current_permissions_of_the_completion_role`)

## 3. UI

- [x] 3.1 `/events` with tabs "Upcoming" and "Manage", period and search filters; nav entry for all signed-in users (verified by `EventRegistrationServiceTests.Overview_filters_by_period_and_search` and manually with Playwright)
- [x] 3.2 `/events/{id}` event page with register, questions, reminder switch, cancel registration; managers: edit, copy, cancel, participant list with remove, paid, completed; history (verified manually with Playwright, en and de)
- [x] 3.3 Event form at `/events/{id}/edit` with registration settings and question editor; copy includes them (verified manually with Playwright)
- [x] 3.4 "My bookings" section "Events"; calendar entries open the event page for viewers (verified by `EventRegistrationServiceTests.Calendar_links_event_entries_for_users_who_may_view_the_event` and manually)
- [x] 3.5 resx en/de for all new strings (verified by `ResourceTests`)

## 4. Docs

- [x] 4.1 `docs/features/events.md` (registration, participants, completion), `bookings.md` (my bookings), `booking-calendar.md`, `roles.md` (deletion rule), `docs/features/index.md`, README feature list, screenshot of the event page (verified by `zensical build --strict` in CI)
- [x] 4.2 Decision log entry 033 in `docs/development/decisions.md` (registration is not a booking)
