## Why

Slotter reports the results of actions (saved, deleted, cannot be booked) in toasts that disappear after a few seconds and appear in a corner, away from the control that caused them. Users with screen readers, screen magnifiers or who read slowly can miss them (WCAG 2.2.1 Timing Adjustable, 4.1.3 Status Messages). Issue #77.

## What Changes

- Results of actions are shown in the page where the action happened: at the top of the page content, next to the form's buttons for actions in a form, or above the booking calendar grid for its selection hint.
- Messages stay until the user dismisses them or opens another page. No toasts.
- Assistive technology announces messages without moving focus: errors at once, success and warnings politely.
- The messages of a new action replace those of the previous one; several messages of one action are shown together.
- An error or warning that appears out of view is scrolled into view; success messages do not scroll.
- Every success message shown today stays, with its text.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `app-layout`: new requirements "Status messages", "Announced status messages", "New action replaces messages" and "Status messages in view".

## Impact

- New status message service and status area component: a page area below the title of every page, form areas in the edit pages, one area above the grid in `BookingCalendar.razor`, and an area in `MainLayout.razor` above the page content as fallback when a page renders none. `MudSnackbarProvider` is removed.
- 71 `ISnackbar` calls in 25 pages move to the new service.
- `Slotter.Tests`: `PageTestContext.Snackbars()` is replaced by `StatusMessages()`, which reads the new service; new tests for the service and component.
- `Slotter.AcceptanceTests`: 4 steps that look for `.mud-snackbar` (`BlockedTimeSteps`, `BookingUiSteps`, `CalendarUiSteps`); bindings for the new scenarios; `covered-scenarios.txt`.
- Docs: decision log entry; feature pages only if they mention notifications.
