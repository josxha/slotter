## 1. Rules and data

- [x] 1.1 Add `EventRegistrationStatus.Waiting` and `WaitingEnded`; audit every status use so counts, free places, participant list and reminders consider only `Registered` (verified by `EventRegistrationServiceTests`, `EventRegistrationServiceWaitingListTests`)
- [x] 1.2 Add `JoinWaitingListProblem`, `LeaveWaitingListProblem` (also used for removal) and problem codes `PlacesLeft`, `AlreadyWaiting`, `NotWaiting` with resx texts en/de (verified by `EventRegistrationRulesTests`)
- [x] 1.3 Extend `CanView` to users who are or were on the waiting list (verified by `EventRegistrationRulesTests`)

## 2. Service

- [x] 2.1 `JoinWaitingListAsync`: reuse the row, store answers, fee, culture, reminder flag, reset marks, position by `RegisteredAt` (verified by `EventRegistrationServiceWaitingListTests`: join, place left, required question, second on list, join again goes to end)
- [x] 2.2 `LeaveWaitingListAsync` and `RemoveFromWaitingListAsync` (manager, reason ≤ 500) (verified by `EventRegistrationServiceWaitingListTests`)
- [x] 2.3 `PromoteAsync` inside the transactions of own cancellation, removal, event save with more or no places; skip deactivated accounts; keep data from joining (verified by `EventRegistrationServiceWaitingListTests`: cancel, more places, fee kept, deactivated skipped, concurrent cancel and register)
- [x] 2.4 End entries when registration is turned off or the event is cancelled (`EventService`) and at the start (`WaitingListService`, registered in `Program.cs`) (verified by `EventRegistrationServiceWaitingListTests` and the `event-waiting-list` scenarios)
- [x] 2.5 Account deletion and data cleanup delete waiting rows in `RegistrationAnonymizer`; `WaitingListService` fills the freed places (verified by `EventRegistrationServiceWaitingListTests`)
- [x] 2.6 Waiting counts and own position in `EventPageInfo`, `EventOverviewItem`, manage list and my registrations (verified by `EventRegistrationServiceWaitingListTests`)

## 3. Emails and event log

- [x] 3.1 Email types `WaitingListJoined`, `WaitingListPromoted`, `WaitingListEnded`, `WaitingListRemoved` with resx en/de, default templates and culture rules; responsible notice on promotion; period-changed email to waiting users (verified by `EventRegistrationServiceWaitingListTests` and the `event-waiting-list` scenarios)
- [x] 3.2 Event types `WaitingListJoined`, `WaitingListLeft` and `WaitingListPromoted` with resx templates en/de (verified by `EventRegistrationServiceWaitingListTests` and the event log scenarios)

## 4. UI

- [x] 4.1 Event page: "Join waiting list", position, "Leave waiting list" with confirmation, waiting count; managers' waiting list with remove and reason (verified by bUnit `EventPageTests`)
- [x] 4.2 Events overview and "Events" on `/bookings`: "waiting list" with position; manage list: waiting column (verified by the `event-registration-ui` and `event-management-ui` scenarios)
- [x] 4.3 All new strings in `AppStrings.resx` and `AppStrings.de.resx`

## 5. Acceptance tests and docs

- [x] 5.1 Bind the new and changed scenarios of `event-waiting-list`, `event-registration`, `event-registration-ui`, `event-management-ui`; list them in `covered-scenarios.txt`; run only these locally
- [x] 5.2 Docs: waiting list in `docs/features/events.md` with screenshot, README feature list, `docs/index.md` card text, `docs/features/index.md` table; waiting-list emails and entries in `docs/get-started/privacy.md`
- [x] 5.3 Screenshots of event page (user and manager) to `pr-screenshots` and the PR description
