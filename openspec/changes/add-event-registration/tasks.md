## 1. Domain and data

- [ ] 1.1 Entities and migration `AddEventRegistration` (D2) (verified by every database test, which applies all migrations)
- [ ] 1.2 `AttributeAnswers` helper shared by booking attributes and event questions (D4) (verified by existing `BookingAttributesTests` and new `EventQuestionTests`)
- [ ] 1.3 `EventAccess` rules: view, register with reason, cancel own, mark completed (D5) (verified by `EventAccessTests`)

## 2. Services

- [ ] 2.1 Event save: registration settings, roles, completion role check (`CanPassOn`, no Administrator), questions, places ≥ registrations, registration not turned off with participants, history fields (verified by `EventServiceTests.Registration_settings_*`, `Completion_role_*`, `Places_not_below_registrations`)
- [ ] 2.2 `EventRegistrationService`: register (serialized, D3), cancel own, remove with reason, mark paid, mark completed with role, list for overview and participants (verified by `EventRegistrationServiceTests`, including concurrent last place)
- [ ] 2.3 Event cancel cancels registrations; delete removes them; move resets reminders (verified by `EventRegistrationServiceTests.Event_cancelled_*`, `Event_moved_*`)
- [ ] 2.4 Emails `EventRegistered`, `EventRegistrationNotice`, `EventRegistrationCancelled`, `EventMoved`, `EventReminder` with resx en/de (verified by `EventRegistrationServiceTests` with the test email sink)
- [ ] 2.5 Registration reminders in `BookingReminderService` (D7) (verified by `ReminderServiceTests.Registration_*`)
- [ ] 2.6 Event log types and resx templates for registration created, cancelled, completed (verified by `EventRegistrationServiceTests`)
- [ ] 2.7 Role deletion check for events (D10) and account deletion participant (D11) (verified by `RoleServiceTests.Delete_role_used_by_event`, `EventRegistrationServiceTests.Deleting_the_participant_account`)

## 3. UI

- [ ] 3.1 `/events` with tabs "Upcoming" and "Manage", period and search filters; nav entry for all signed-in users (verified by `EventAccessTests` and manually with Playwright)
- [ ] 3.2 `/events/{id}` event page with register, questions, reminder switch, cancel registration; managers: edit, copy, cancel, participant list with remove, paid, completed; history (verified manually with Playwright, en and de)
- [ ] 3.3 Event form at `/events/{id}/edit` with registration settings and question editor; copy includes them (verified manually with Playwright)
- [ ] 3.4 "My bookings" section "Events"; calendar entries open the event page for viewers (verified by `BookingCalendarServiceTests` for the link rule and manually)
- [ ] 3.5 resx en/de for all new strings (verified by `ResourceTests`)

## 4. Docs

- [ ] 4.1 `docs/features/events.md` (registration, participants, completion), `bookings.md` (my bookings), `booking-calendar.md`, `roles.md` (deletion rule), `docs/features/index.md`, README feature list, screenshot of the event page (verified by `zensical build --strict` in CI)
- [ ] 4.2 Decision log entry 033 in `docs/development/decisions.md` (registration is not a booking)
