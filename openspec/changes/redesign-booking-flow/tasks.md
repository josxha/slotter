## 1. Domain

- [x] 1.1 `BookingSlots.FreeStarts` (verified by `BookingSlotsTests`: start times around a booking, fully booked day, end rules, start not in the past, several resources, several instances)
- [x] 1.2 `BookingService.GetFreeStartsAsync` with the target user's schedules (verified by `BookingServiceTests`: role schedule, month range)

## 2. UI

- [x] 2.1 Resource and group chips, preselection (verified manually with Playwright)
- [x] 2.2 Duration with grid steps and minimum (verified manually with Playwright)
- [x] 2.3 Month calendar with disabled days, month navigation (verified manually with Playwright)
- [x] 2.4 Start time buttons, details step, save, conflict on save (verified manually with Playwright, en and de)
- [x] 2.5 `BookingForm` only for editing; resx en/de

## 3. Docs

- [x] 3.1 `docs/user-guide/bookings.md` with the new steps (verified by `zensical build --strict`)
