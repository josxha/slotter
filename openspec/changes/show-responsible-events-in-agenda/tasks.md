## 1. View rule

- [ ] 1.1 Add `IsResponsible` to `RegistrationUserState`, allow it in `EventRegistrationRules.CanView`, set it in `EventRegistrationService` for single-event checks; verify with `EventRegistrationRulesTests` and an `EventRegistrationServiceTests` case for a responsible user without "Manage events" and registration off.

## 2. Agenda

- [ ] 2.1 Add `EventRegistrationService.GetResponsibleAsync`; verify with `EventRegistrationServiceTests` (scheduled only, not ended, before the end of the period).
- [ ] 2.2 Add `AgendaKind.Responsible`, list responsible events once in `HomeService.GetAgendaAsync`, drop event bookings and duplicate overview entries; verify with `HomeServiceTests` (event with 2 used instances listed once, event without resources, responsible and registered).
- [ ] 2.3 Show the kind on `Home.razor` with resx keys `Home_Kind_Responsible` (en, de); verify with the bUnit home page test.
- [ ] 2.4 Update the step bindings of "home-page: Responsible for an event", bind "Responsible for an event without registration" and "event-registration: Responsible user", list them in `covered-scenarios.txt`; verify by running these scenarios locally.
- [ ] 2.5 Update `docs/features/home.md` (agenda lists the events you are responsible for); verify the docs build in strict mode.

## Workflow follow-up

- Draft pull request with screenshots of the agenda, AI review, try-out by the person.
- Archive the change after the person confirms the pull request, then mark it ready.
