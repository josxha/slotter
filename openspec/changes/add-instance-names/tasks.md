## 1. Instance names

- [ ] 1.1 `ResourceInstance` entity, migration naming existing instances "1".."n" (verify: migration test)
- [ ] 1.2 `ResourceService`: validate names, keep count equal to rows, no rows for one instance, copy names (verify: `ResourceServiceTests` duplicate, same name in two resources, back to one instance, copy)
- [ ] 1.3 Resource form: name per instance, next free number, remove per row (verify: bUnit resource form tests)

## 2. Blocks

- [ ] 2.1 `BlockedTimeInstance`, mode "selected", validation of at least one instance per resource with several instances (verify: `BlockedTimeServiceTests`)
- [ ] 2.2 Counting: distinct selected instances plus numbers, capped (verify: `BlockedTimeQueriesTests`, `BookingConflictsTests` "Same instance blocked twice")
- [ ] 2.3 Removing an instance in a block that has not ended is rejected; ended blocks keep the name; rename updates the name (verify: `ResourceServiceTests`)
- [ ] 2.4 Block events list selected instances (verify: event log test)

## 3. UI

- [ ] 3.1 Block form "selected" mode, block list column, search, copy (verify: bUnit block page tests)
- [ ] 3.2 Booking page shows blocks of selected instances with names; calendar unchanged (verify: bUnit booking page test, `CalendarLayoutTests`)
- [ ] 3.3 en and de resx for all new texts (verify: resx completeness test)

## 4. Backups

- [ ] 4.1 New sections, format version +1 with upgrade naming instances (verify: backup format and round-trip tests)

## 5. Acceptance tests

- [ ] 5.1 Bind new scenarios and list them in `covered-scenarios.txt`; adjust bindings of modified block scenarios if wording changed (verify: local run of these scenarios)

## 6. Docs

- [ ] 6.1 Resource and block feature pages mention instance names and blocking selected instances (verify: Zensical strict build)
- [ ] 6.2 Decision log entry: instance rows with kept count (verify: review)
