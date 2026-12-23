## 1. Event bookings without user

- [ ] 1.1 Create and sync event bookings with `UserId = null`, stop moving them on a responsible change; add the migration clearing `UserId` of existing event bookings; verify with `BookingServiceTests`/`EventServiceTests` (two bookings without user, responsible change keeps bookings unchanged) and a migration test.
- [ ] 1.2 Let the responsible user open the event's bookings and give the user feedback; verify with `BookingServiceTests` (open and feedback by the responsible user without "View bookings").
- [ ] 1.3 Show "Event: <name>" in place of the user in "All bookings" and on the details page, keep event bookings out of "My bookings"; verify with the bUnit tests of the bookings pages.
- [ ] 1.4 Update anonymizer and deletion tests for event bookings without user; verify with `BookingAnonymizerTests` and `BookingDeletionParticipantTests`.

## 2. Responsible events

- [ ] 2.1 Add `IsResponsible` to `RegistrationUserState`, allow it in `CanView`, set it for single-event checks; verify with `EventRegistrationRulesTests` and an `EventRegistrationServiceTests` case (responsible, no "Manage events", registration off).
- [ ] 2.2 Add `EventRegistrationService.GetResponsibleAsync`; verify with `EventRegistrationServiceTests` (scheduled only, not ended, before the end of the period).
- [ ] 2.3 Add `AgendaKind.Responsible` and list responsible events once in `HomeService.GetAgendaAsync`, show it on `Home.razor` with resx `Home_Kind_Responsible` (en, de); verify with `HomeServiceTests` and the bUnit home page test.

## 3. Acceptance tests and docs

- [ ] 3.1 Update step bindings of the changed scenarios in `covered-scenarios.txt`, bind the new ones (home-page, bookings, booking-ui, event-registration) and list them; verify by running these scenarios locally.
- [ ] 3.2 Update `docs/features/home.md`, `bookings.md` and `events.md`; verify the docs build in strict mode.

## Workflow follow-up

- Draft pull request with screenshots, AI review, try-out by the person.
- Archive the change after the person confirms the pull request, then mark it ready.
