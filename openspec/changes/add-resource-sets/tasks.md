## 1. Model

- [x] 1.1 `Resource.Kind`, `SetId`, migration (`Instances = 1`), backup format +1 with upgrade (verify: migration test, `BackupFormatTests`)
- [x] 1.2 `ResourceService`: kind rules, member clean-up, group of set, `Instances` count, delete and kind change rules (verify: `ResourceServiceTests`)

## 2. Booking and blocks

- [x] 2.1 `BookingRules` `NotBookable` for members; booking page, calendar and statistics lists without members (verify: `BookingServiceTests`, `BookingCalendarServiceTests`)
- [x] 2.2 `BlockedTimeQueries.Intervals` with member blocks merged per member; booking check, conflicts, calendar rows, event availability (verify: `BlockedTimeServiceTests`, `EventServiceTests`)
- [x] 2.3 Booking page notes for blocked members (verify: `BlockedTimeServiceTests`, acceptance)
- [x] 2.4 Events: members only as blocked resources (verify: `EventServiceTests`)

## 3. UI

- [x] 3.1 Resource form: kind, member form, member list of a set with "Add member"; resource list with members below their set (verify: bUnit resource pages)
- [x] 3.2 Block form: members below their set, group selection without members (verify: bUnit block form)
- [x] 3.3 en and de resx for all new texts

## 4. Acceptance tests

- [x] 4.1 Driver arranges "with n instances" as a set with n members; bind new and changed scenarios, list them in `covered-scenarios.txt` (verify: local run of these scenarios)

## 5. Docs

- [x] 5.1 Resources, blocks and calendar feature pages, decision log entry (verify: Zensical strict build)

## 6. Blocked instances per resource

- [x] 6.1 `BlockedTimeResource.Instances` replaces `BlockedTime.Instances` (same migration, backup format 18 upgrade moves the value); queries, conflicts, booking page, calendar, events and event log read it (verify: `BlockedTimeServiceTests`, `BlockedTimeConflictsTests`, `EventServiceTests`, `BackupFormatTests`)
- [x] 6.2 Block form: sets and single resources only; per set with more than one member "all members", "number of members" or "selected members"; block list shows counts per resource (verify: bUnit block pages)
- [x] 6.3 Bind the new and changed block scenarios (verify: local run of these scenarios)
- [x] 6.4 Blocks feature page (verify: Zensical strict build)

## 7. Members in the set form

- [x] 7.1 Kind "member" only for existing resources; a saved set adds new members from name and description; members offered only once the set is saved; a new set stays open after saving (verify: `ResourceEditPageTests`)
- [x] 7.2 Bind "No member kind for a new resource" and the changed "Add a member to a set" (verify: local run of the resource UI scenarios)
