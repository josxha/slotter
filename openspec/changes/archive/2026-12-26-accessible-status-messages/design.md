## Context

Pages report results with `ISnackbar.Add(text, Severity)` (71 calls in 25 pages); `MudSnackbarProvider` in `MainLayout.razor` shows them as toasts. Routing is Interactive Server, so the layout and scoped services live for the circuit and a toast survives `NavigationManager.NavigateTo`. Static account pages (`[ExcludeFromInteractiveRouting]`) already show results inline with `Account/Shared/StatusMessage.razor` and are not part of this change.

Tests read toasts through `PageTestContext.Snackbars()` (17 test files); 4 acceptance steps locate `.mud-snackbar`.

## Goals / Non-Goals

**Goals:**

- One service and one component that every interactive page uses for results of actions.
- Messages placed where the action happened (decided with the person, see below), kept across the redirect after a save, cleared on the next page change.

**Non-Goals:**

- Static account pages and `StatusMessage.razor`.
- Field validation messages; they stay at their fields.
- Notices that are not results of an action (maintenance notice, "No opening hours exist").
- Removing or rewording success messages.

## Decisions

- **Placement (agreed with the person in explore; design, not spec).**
  - Page area: directly below the page title, rendered by each routable page in `Components/Pages`. For results after a redirect and for actions without a form (deleting from a list, actions on detail pages). Pages have no shared title component, so each page places it; a test checks that every routable page renders one. `MainLayout.razor` renders a layout area above `@Body` as fallback, which shows messages only when the page renders no area. A shared title component that includes the area is left to a later issue.
  - Form area: directly above the Save/Back buttons of a form, for actions in that form that keep the user on the page (failed save, hint or warning after saving, failed email).
  - Calendar area: directly above the grid in `BookingCalendar.razor`, for the "cannot be booked" hint.
- **`StatusMessages` service (scoped).** Holds one set of messages (text, severity) and the name of its target area. `Show(area, params messages)` replaces the current set; one call carries all messages of an action, so they show together. `ShowOnNextPage(...)` is used before `NavigateTo` and keeps the set for exactly one location change; it targets the page area, because the target page may render its form area only after loading. Until that change no area shows the set, so the page being left neither shows nor announces it. Any other `LocationChanged` to another path clears the set. A change of the query only stays on the same page and keeps it, because the calendar rewrites its URL right after it opens (view, date) and lists keep filters there. The calendar clears its own hint (`Clear("calendar")`) when the user shows another day, week or filter. An event `Changed` lets areas re-render. Alternative (detect "added right before navigating" without a second method) rejected: depends on call order inside handlers.
- **`StatusArea` component.** Parameter `Name` (default `"page"`). Areas register with the service while rendered. The page area also shows a set whose target area is not rendered, and the layout area a set that no rendered area shows, so a wrong or missing area never hides a message. Each area renders two live regions that are always in the DOM, `role="alert"` for errors and `role="status"` for success and warnings, and puts the messages inside them as `MudAlert` with a close button (its accessible name comes from MudBlazor's translations, en and de). The alerts get no role of their own, so regions do not nest. Each `Show` gives messages new ids used as `@key`, so a repeated identical message is replaced in the DOM and announced again. Alternative (MudSnackbar with `RequireInteraction`): still in a corner, which the issue names as the remaining problem; its live-region behavior is not under our control.
- **Dismiss.** The close button removes that message. Focus moves to the area container (`tabindex="-1"`), because the focused button disappears. The container is a group named "Status messages" (`role="group"`, `aria-label`), so screen readers announce where the focus is; not a landmark, because a page has several areas.
- **Scrolling.** After an area renders a set with an error or warning, it calls a small JS module that runs `scrollIntoView({ block: "nearest" })` on the area. That does nothing if the area is in view. No smooth scrolling (respects reduced motion without a check). Success messages never scroll. Focus does not move.
- **Areas per page.** Each form page renders one form area named `"form"`. Pages with several independent sections (user page: details, password, deactivate/delete) use the form area at the main form's buttons and the page area for the other sections; errors there scroll into view.
- **Tests.** `PageTestContext.Snackbars()` becomes `StatusMessages()` and reads the service, so the 17 test files only rename the call. `MudSnackbarProvider` is no longer rendered in tests or the layout, and `AddMudServices` stays unchanged.
- **Decision log.** New entry "Status messages instead of toasts" in `docs/development/decisions.md`.

## Risks / Trade-offs

- [A call left on `ISnackbar` would render nothing once the provider is removed] → Remove every `ISnackbar` injection; a test asserts that no component of the `Slotter` assembly has an `ISnackbar` property.
- [A message set targets an area the page does not render] → Fallback to the page area; covered by a `StatusAreaTests` case.
- [Screen readers skip a region whose content appears in the same render as the region] → Regions are part of the layout and pages from the first render; only their content changes.
- [Message at the top is out of view after an action deep in a long list] → Success does not scroll by decision; the result (row removed) is visible where the user is; errors and warnings scroll.

## Migration Plan

Code only, no data or configuration. Rollback by reverting the pull request.
