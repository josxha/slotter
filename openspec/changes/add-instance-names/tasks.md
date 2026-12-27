## 1. Instance names

- [x] 1.1 `ResourceInstance` entity, migration naming existing instances "1".."n" (verify: migration test)
- [x] 1.2 `ResourceService`: validate names, keep count equal to rows, no rows for one instance, copy names (verify: `ResourceServiceTests` duplicate, same name in two resources, back to one instance, copy)
- [x] 1.3 Resource form: name per instance, next free number, remove per row (verify: bUnit resource form tests)

## 2. Blocks

- [x] 2.1 `BlockedTimeInstance`, mode "selected", validation of at least one instance per resource with several instances (verify: `BlockedTimeServiceTests`)
- [x] 2.2 Counting: distinct selected instances plus numbers, capped (verify: `BlockedTimeQueriesTests`, `BookingConflictsTests` "Same instance blocked twice")
- [x] 2.3 Removing an instance in a block that has not ended is rejected; ended blocks keep the name; rename updates the name (verify: `ResourceServiceTests`)
- [x] 2.4 Block events list selected instances (verify: event log test)

## 3. UI

- [x] 3.1 Block form "selected" mode, block list column, search, copy (verify: bUnit block page tests)
- [x] 3.2 Booking page shows blocks of selected instances with names; calendar unchanged (verify: bUnit booking page test, `CalendarLayoutTests`)
- [x] 3.3 en and de resx for all new texts (verify: resx completeness test)

## 4. Backups

- [x] 4.1 New sections, format version +1 with upgrade naming instances (verify: backup format and round-trip tests)

## 5. Acceptance tests

- [x] 5.1 Bind new scenarios and list them in `covered-scenarios.txt`; adjust bindings of modified block scenarios if wording changed (verify: local run of these scenarios)

## 6. Docs

- [x] 6.1 Resource and block feature pages mention instance names and blocking selected instances (verify: Zensical strict build)
- [x] 6.2 Decision log entry: instance rows with kept count (verify: review)
