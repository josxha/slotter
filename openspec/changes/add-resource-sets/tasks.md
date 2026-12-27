## 1. Model

- [ ] 1.1 `Resource.Kind`, `SetId`, migration (`Instances = 1`), backup format +1 with upgrade (verify: migration test, `BackupFormatTests`)
- [ ] 1.2 `ResourceService`: kind rules, device clean-up, group of set, `Instances` count, delete and kind change rules (verify: `ResourceServiceTests`)

## 2. Booking and blocks

- [ ] 2.1 `BookingRules` `NotBookable` for devices; booking page, calendar and statistics lists without devices (verify: `BookingServiceTests`, `BookingCalendarServiceTests`)
- [ ] 2.2 `BlockedTimeQueries.Intervals` with device blocks merged per device; booking check, conflicts, calendar rows, event availability (verify: `BlockedTimeServiceTests`, `EventServiceTests`)
- [ ] 2.3 Booking page notes for blocked devices (verify: `BlockedTimeServiceTests`, acceptance)
- [ ] 2.4 Events: devices only as blocked resources (verify: `EventServiceTests`)

## 3. UI

- [ ] 3.1 Resource form: kind, device form, device list of a set with "Add device"; resource list with devices below their set (verify: bUnit resource pages)
- [ ] 3.2 Block form: devices below their set, group selection without devices (verify: bUnit block form)
- [ ] 3.3 en and de resx for all new texts

## 4. Acceptance tests

- [ ] 4.1 Driver arranges "with n instances" as a set with n devices; bind new and changed scenarios, list them in `covered-scenarios.txt` (verify: local run of these scenarios)

## 5. Docs

- [ ] 5.1 Resources, blocks and calendar feature pages, decision log entry (verify: Zensical strict build)
