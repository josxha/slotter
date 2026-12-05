## 1. Domain and service

- [x] 1.1 `CalendarLayout.Assign` and free row count (verified by `CalendarLayoutTests`: minimal rows for overlaps, adjacent entries share a row, partial block expanded, free count n and 0, single instance without free row, kept bookings over a block)
- [x] 1.2 `BookingCalendarService.GetDayAsync`: rows by group and name, group filter, time range from the viewer's applicable schedules and bookings, closed periods, uncancelled bookings and blocked times of the day, `CanBook` (verified by `BookingCalendarServiceTests`)
- [x] 1.3 Free slot flags per bookable row: open, not ended, free instance, slot grid (verified by `BookingCalendarServiceTests`)
- [x] 1.4 Privacy: no user, id or details for other users' bookings without "View bookings"; own bookings with id; viewers and administrators with user name and id (verified by `BookingCalendarServiceTests`)

## 2. UI

- [x] 2.1 Page `/calendar` with day navigation, date picker, group chips, URL state, grid with compact rows and free row, shading, tooltips, links; navigation entry (verified manually with Playwright, en and de, desktop and narrow width)
- [x] 2.2 Click and drag selection (`BookingCalendar.razor.js`; selection rules verified by `CalendarLayoutTests`), minimum duration, stop at taken slots, opens `/book` with `start`/`end` (verified manually with Playwright, mouse and touch emulation)
- [x] 2.3 Booking page reads `start`/`end`: details step if free, else start times of the day (verified manually with Playwright: drag opens the details step, a taken start shows the start times; no component test library, see decision 029)
- [x] 2.5 Week view: day/week toggle, URL `view=week`, days open for any role, common hours, previous/next by week (verified by `BookingCalendarServiceTests` and manually with Playwright)
- [x] 2.4 resx en/de for all new strings (verified by `ResourceTests`)

## 3. Docs

- [x] 3.1 `docs/features/booking-calendar.md`, `docs/features/index.md`, cards on `docs/index.md`, README feature list, `zensical.toml` nav, screenshot (verified by `zensical build --strict`)
- [x] 3.2 Decision log entry for D1 and D2 in `docs/development/decisions.md`

## Workflow follow-up

- [ ] AI code review, then archive the change and switch doc spec links to `openspec/specs/`.
