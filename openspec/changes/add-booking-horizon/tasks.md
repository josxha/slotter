## 1. Model and rules

- [ ] 1.1 Add `BookingHorizonMinutes` to `BookingSettings`, `ResourceOverrides.BookingHorizon`, resolver on `Resource`, copy/upgrade handling; verify with `ResourceGroupDefaultsTests`
- [ ] 1.2 Validate the range in `ResourceRules` for group and resource; verify with `ResourceRulesTests`
- [ ] 1.3 Migration `AddBookingHorizon`; backup format +1 with upgrade step; verify with `BackupServiceTests`

## 2. Booking checks

- [ ] 2.1 Permission `IgnoreBookingHorizon` (catalog, category "Bookings", resx en/de); verify with permission catalog tests
- [ ] 2.2 Horizon check in `BookingService` (create and change, unchanged start allowed, warning for the permission, events unaffected) with message naming the latest start; verify with `BookingServiceTests`
- [ ] 2.3 Start times on the booking page and staff edit form limited by the horizon, hint for days without start times, "any" of a group; verify with bUnit `BookingWizard` tests
- [ ] 2.4 Calendar selection limited by the horizon; verify with calendar tests

## 3. UI forms

- [ ] 3.1 Booking horizon in `BookingSettingsEditor` (group form and resource form with "Overrides booking horizon", duration with unit, empty = no limit); verify with `ResourceEditPageTests` and group form tests

## 4. Acceptance tests and docs

- [ ] 4.1 Bind the new and changed scenarios and list them in `covered-scenarios.txt`; run them locally
- [ ] 4.2 Update `docs/features/` (resources, booking), decision log entry; build docs in strict mode
- [ ] 4.3 Screenshots of the group/resource form and the booking page hint for the PR
