## Why

Users switch between day and week view each time they open the calendar. Wide screens fit the week, phones fit a day.

## What Changes

- The calendar remembers the last chosen view (day or week) on the device.
- Without a stored choice, the first visit shows the week on wide screens (from 960 px, the MudBlazor `md` breakpoint) and the day on narrow screens, and stores this.
- A view in the URL (`view=day` or `view=week`) wins and is not stored, so shared links do not change the receiver's setting. The page now always writes the view into the URL.

## Capabilities

### Modified Capabilities

- `booking-calendar`: remembered view.

## Impact

- `BookingCalendar.razor` and `BookingCalendar.razor.js` (`localStorage` key `slotter.calendar.view`).
- Docs: `docs/features/booking-calendar.md`.
- No server-side storage, no schema change.
