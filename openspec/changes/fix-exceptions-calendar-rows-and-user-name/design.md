# Design

## Exceptions on the same date

- `OpeningHoursException.ConflictsWith`: dates overlap and (one is closed or a window of one overlaps a window of the other). The validator reports `ExceptionsOverlap` only for conflicts.
- `OpeningHoursSchedule.ExceptionsOn(date)` replaces `ExceptionOn`. The calculator unites the windows of all exceptions of the date and joins their reasons with ", " (ordered by first window).
- No schema change.

## Calendar rows with blocked times

`CalendarLayout.Rows` places bookings first (greedy partitioning as before). Each blocked instance then takes the first row that is free during it, else a new row while rows < instances, else the first row. Blocked entries come first within a row, so bookings render on top (same `z-index`, later in DOM).

Bookings alone may still need more rows than instances (overbooking through staff edits); that case is unchanged.

## Display name

`SlotterClaimsPrincipalFactory` (derived from `UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>`) adds claim `slotter:display_name` with "first last" or the user name. `ClaimsPrincipal.DisplayName()` falls back to `Identity.Name`. The claim is renewed at sign-in and at security stamp validation, so an administrator's name change shows within that interval. Reading the name from the database on each render was rejected: one query per page for a value that rarely changes.

## Picker width

MudBlazor passes a picker's `Style` (e.g. `max-width: 140px`) to the popover paper and its toolbar. `app.css` resets `max-width` there, so fields stay narrow and popovers keep their default width.
