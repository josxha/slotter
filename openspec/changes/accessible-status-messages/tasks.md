## 1. Service and component

- [x] 1.1 Add the scoped `StatusMessages` service (`Show`, `ShowOnNextPage`, clear on `LocationChanged`, `Changed` event, area registration) and register it in `Program.cs`; verify with `StatusMessagesTests` (replace, several messages of one action, kept for one navigation after `ShowOnNextPage`, cleared when another page opens, kept on query-only changes of the same page, `Clear` of one area).
- [x] 1.2 Add the `StatusArea` component (always-present `role="alert"` and `role="status"` regions, alerts with close button named by MudBlazor's translations, new `@key` per `Show`, focus to the area on dismiss, fallback to the page area for unrendered target areas); verify with `StatusAreaTests` (roles per severity, dismiss, close button name in en and de, fallback, repeated message re-rendered).
- [x] 1.3 Add the JS module that scrolls an area into view for errors and warnings; call it from `StatusArea` after render; verify with `StatusAreaTests` (invoked for error and warning, not for success).
- [x] 1.4 Put the fallback layout area in `MainLayout.razor` above `@Body` and remove `MudSnackbarProvider`; verify with `StatusMessagesTests` (layout area only without page area) and the acceptance scenarios of 3.2.
- [x] 1.5 Render the page area below the title of every routable page in `Components/Pages`; add a test that every such page renders a `StatusArea`.

## 2. Pages

- [x] 2.1 Lists (resources, groups, options, opening hours, roles, announcements, blocks): move delete results to the page area; verify with the existing list page tests after 2.6.
- [x] 2.2 Edit forms (resource, group, option, opening hours, announcement, block, role, user, event, booking, book): add the form area above Save/Back; failed saves and warnings go to the form area, success before `NavigateTo` uses `ShowOnNextPage`; verify with the existing edit page tests after 2.6.
- [x] 2.3 Booking details, event page, participant list, backups, data cleanup: results to the form area of their form or to the page area; verify with `BookingCompletionPageTests`, `BookingFieldEditorTests`, `BackupsPageTests` and the event page tests.
- [x] 2.4 Booking calendar: add an area above the grid for the "cannot be booked" hint; verify with the acceptance scenario "Interval rejected by the booking rules".
- [x] 2.5 Remove every `ISnackbar` injection; add a test that no component of the `Slotter` assembly has an `ISnackbar` property.
- [x] 2.6 Rename `PageTestContext.Snackbars()` to `StatusMessages()`, read the service, stop rendering `MudSnackbarProvider`; update the 17 test files; run `dotnet test Slotter.Tests` in full (test infrastructure changed).

## 3. Acceptance tests

- [x] 3.1 Update the steps that locate `.mud-snackbar` in `BlockedTimeSteps`, `BookingUiSteps` and `CalendarUiSteps` to the status area; run their scenarios.
- [x] 3.2 Bind the new `app-layout` scenarios in `LayoutSteps` (message stays, dismiss, another page, announced at once with focus on the save button, announced without interrupting, success replaces an error, error in view when it appears above the view); add them to `covered-scenarios.txt`; run them with `--filter "FeatureTitle=app-layout"`.
- [x] 3.3 Run `openspec validate --all --strict`.

## 4. Docs

- [x] 4.1 Add decision "Status messages instead of toasts" to `docs/development/decisions.md`.
- [x] 4.2 Check `docs/features/` for mentions of notifications; update only where the text no longer fits.

## Workflow follow-up

- Draft pull request with before/after screenshots (page area after a save, form area after a failed save, calendar hint) on the fork's `pr-screenshots` branch.
- AI review and fixes; the person tries the pull request and confirms.
- Archive (`/openspec-archive-change`), then mark the pull request ready.
