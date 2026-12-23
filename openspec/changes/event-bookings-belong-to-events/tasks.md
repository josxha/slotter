## 1. Event bookings without user

- [x] 1.1 Create and sync event bookings with `UserId = null`, stop moving them on a responsible change; add the migration clearing `UserId` of existing event bookings; verify with `EventServiceTests` (two bookings without user, responsible change keeps bookings unchanged) and a migration test.
- [x] 1.2 Let the responsible user open the event's bookings and give the user feedback; verify with `EventServiceTests` (open by the responsible user without "View bookings"; feedback in `BookingFieldServiceTests`).
- [x] 1.3 Show "Event: <name>" in place of the user in "All bookings" and on the details page, keep event bookings out of "My bookings"; verify with the bUnit tests of the bookings pages.
- [x] 1.4 Check anonymizer and account deletion with event bookings without user; verify with the data-cleanup acceptance scenario "Anonymize event bookings" and the `Users.`/`DataCleanup` test folders.

## 2. Responsible events

- [x] 2.1 Add `IsResponsible` to `RegistrationUserState`, allow it in `CanView`, set it for single-event checks; verify with `EventRegistrationRulesTests` and an `EventRegistrationServiceTests` case (responsible, no "Manage events", registration off).
- [x] 2.2 Add `EventRegistrationService.GetResponsibleAsync`; verify with `EventRegistrationServiceTests` (scheduled only, not ended, before the end of the period).
- [x] 2.3 Add `AgendaKind.Responsible` and list responsible events once in `HomeService.GetAgendaAsync`, show it on `Home.razor` with resx `Home_Kind_Responsible` (en, de); verify with `HomeServiceTests` and the home-page acceptance scenarios.

## 3. Review follow-up

- [x] 3.1 List the event's bookings on the event page for users who may open them (`BookingService.GetEventBookingsAsync`, resx `Event_Field_Bookings`); verify with `EventServiceTests` and the event-registration-ui acceptance scenarios.

## 4. Acceptance tests and docs

- [x] 4.1 Update step bindings of the changed scenarios in `covered-scenarios.txt`, bind the new ones (home-page, bookings, booking-ui, event-registration) and list them; verify by running these scenarios locally.
- [x] 4.2 Update `docs/features/home.md`, `bookings.md` and `events.md`; verify the docs build in strict mode.

## Workflow follow-up

- Draft pull request with screenshots, AI review, try-out by the person.
- Archive the change after the person confirms the pull request, then mark it ready.
