## 1. Domain and service

- [ ] 1.1 `CalendarLanes.Assign` (verified by `CalendarLanesTests`: one instance, two instances overlapping, adjacent entries share a lane, partial block expanded, overflow lane)
- [ ] 1.2 `BookingCalendarService.GetDayAsync`: rows by group and name, group filter, time range from the viewer's applicable schedules and bookings, closed periods, uncancelled bookings and blocked times of the day, `CanBook` (verified by `BookingCalendarServiceTests`)
- [ ] 1.3 Privacy: no user, id or details for other users' bookings without "View bookings"; own bookings with id; viewers and administrators with user name and id (verified by `BookingCalendarServiceTests`)

## 2. UI

- [ ] 2.1 Page `/calendar` with day navigation, date picker, group chips, URL state, grid with lanes, shading, tooltips, links; navigation entry (verified manually with Playwright, en and de, desktop and narrow width)
- [ ] 2.2 resx en/de for all new strings (verified by `ResourceTests`)

## 3. Docs

- [ ] 3.1 `docs/features/booking-calendar.md`, `docs/features/index.md`, cards on `docs/index.md`, README feature list, `zensical.toml` nav, screenshot (verified by `zensical build --strict`)
- [ ] 3.2 Decision log entry for D1 and D2 in `docs/development/decisions.md`

## Workflow follow-up

- [ ] AI code review, then archive the change and switch doc spec links to `openspec/specs/`.
