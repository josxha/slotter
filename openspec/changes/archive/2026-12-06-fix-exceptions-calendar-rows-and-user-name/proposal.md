# Proposal

## Why

- Two open exceptions on the same date (e.g. 00:00–00:03 and 23:00–24:00) are rejected as overlapping, although their hours do not overlap.
- The exception dialog accepts an empty reason; the error only appears when the schedule is saved.
- A booking kept during a blocked time gets an extra calendar row, so a resource with 5 instances can show 6 rows.
- The app bar shows the user name or email instead of the person's name.
- Date and time pickers next to narrow fields open cut off at the field's width.

## What Changes

- Open exceptions may share dates if their time windows do not overlap; their windows add up. A closed exception still conflicts with every exception on the same date.
- The exception dialog requires a reason before it closes.
- Calendar rows of a resource do not exceed its instances because of blocked times; a kept booking is drawn on top of a blocked bar.
- The user menu shows "first last", else the user name.
- Picker popovers keep their own width (style fix, no spec change).

## Capabilities

### New Capabilities

### Modified Capabilities
- `opening-hours`: "Date exceptions" allows open exceptions with disjoint windows on the same date.
- `opening-hours-management-ui`: "Manage exceptions in the form" requires the reason in the dialog.
- `booking-calendar`: "Compact rows for instances" caps rows added by blocked times.
- `app-layout`: "User menu" shows the person's name.

## Impact

- Changed: `OpeningHoursException`, `OpeningHoursSchedule.ExceptionsOn`, `OpeningHoursCalculator`, `ScheduleValidator`, `ExceptionDialog`, `CalendarLayout.Rows`, `UserMenu`, `app.css`.
- New: `SlotterClaimsPrincipalFactory` (display name claim).
