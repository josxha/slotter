## 1. Model and rules

- [x] 1.1 Add `BookingHorizonMinutes` to `BookingSettings`, `ResourceOverrides.BookingHorizon`, resolver on `Resource`, copy/upgrade handling; verify with `ResourceGroupDefaultsTests`
- [x] 1.2 Validate the range in `ResourceRules` for group and resource; verify with `ResourceRulesTests`
- [x] 1.3 Migration `AddBookingHorizon`; backup format +1 with upgrade step; verify with `BackupFormatTests` and `BackupsPageTests`

## 2. Booking checks

- [x] 2.1 Permission `IgnoreBookingHorizon` (catalog, category "Bookings", resx en/de); verify with `RoleRulesTests`
- [x] 2.2 Horizon check in `BookingService` (create and change, unchanged start allowed, warning for the permission, events unaffected) with message naming the latest start; verify with `BookingServiceTests`
- [x] 2.3 Start times on the booking page limited by the horizon, hint with horizon and latest start, "any" of a group (longest horizon); the staff edit form reports it through the live check; verify with `BookingHorizonTests` and the booking-ui scenarios
- [x] 2.4 Calendar selection starts within the horizon; verify with `CalendarLayoutTests` and the booking-calendar scenario

## 3. UI forms

- [x] 3.1 Booking horizon in `BookingSettingsEditor` (group form and resource form with "Overrides booking horizon", duration with unit, empty = no limit); verify with the resource-management-ui scenarios

## 4. Acceptance tests and docs

- [x] 4.1 Bind the new and changed scenarios and list them in `covered-scenarios.txt`; run them locally
- [x] 4.2 Update `docs/features/` (resources, booking), decision log entry; build docs in strict mode
- [x] 4.3 Screenshots of the group/resource form and the booking page hint for the PR
