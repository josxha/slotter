## Why

The booking calendar shades closed times but does not show which schedule a resource is open by. When a resource has several schedules (for example a default schedule and one for a role), users cannot tell the windows apart.

## What Changes

- A schedule gets an optional colour from a fixed set of pastel colours (green, blue, yellow, orange, red, purple, teal, grey).
- The opening hours form offers the colour; the list shows it as a swatch. Copying a schedule copies its colour.
- The booking calendar draws the open windows of each coloured schedule of a resource as a background band in the resource's row, for every viewer, and shows a legend with the schedule names below the grid.
- Schedules without a colour look as before.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `opening-hours`: optional colour of a schedule.
- `opening-hours-management-ui`: choose and show the colour.
- `booking-calendar`: coloured open windows and legend.

## Impact

- `OpeningHoursSchedule.Color` (`ScheduleColor`, stored as text); migration `AddScheduleColor`.
- `BookingCalendarService`, `CalendarLayout.Highlights`, `CalendarResource.Highlights`; `BookingCalendar.razor`, `app.css`.
- `OpeningHoursEdit.razor`, `OpeningHoursList.razor`, `ScheduleForm`, `ScheduleColors`.
- Docs: `docs/features/opening-hours.md`, `docs/features/booking-calendar.md`.
