## 1. Permission and visibility

- [ ] 1.1 `Permissions.ViewBookings` with resx en/de (verified by `PermissionTests`: catalog lists it)
- [ ] 1.2 Visibility rule without `BookForOthers` (verified by `BookingServiceTests`: staff without view permission, booking made for another user, viewer)
- [ ] 1.3 `GetAllAsync` with filters and paging (verified by `BookingServiceTests`: filter by resource, user search, period, cancelled, no permission)

## 2. History

- [ ] 2.1 Entity `BookingChange`, migration `AddBookingChanges` (verified by `DatabaseMigrationTests`, `MigrationSafetyTests`)
- [ ] 2.2 Entries on create, change, cancel and resource deletion; actor cleared on account deletion (verified by `BookingServiceTests`: note changed, resource deleted, cancelled, deleted actor)
- [ ] 2.3 `LineDiff` (verified by `LineDiffTests`: unchanged, replaced line, added and removed lines, empty before)

## 3. UI

- [ ] 3.1 `/bookings` without "made for others", tab "All bookings" with filters (verified manually with Playwright, en and de)
- [ ] 3.2 History on the details page with diff (verified manually with Playwright)

## 4. Docs

- [ ] 4.1 `docs/user-guide/bookings.md` (all bookings, history), roles page permission list (verified by `zensical build --strict`)
