## Why

Many organization logos already contain the organization's name. With such a logo in `App:Logo`, the page header shows the name twice: in the logo and as text next to it. Operators need a way to show only the logo.

## What Changes

- New optional setting `App:ShowNameInHeader` (default `true`). With `false`, the page header shows the logo without the instance name next to it.
- The browser tab title and every other use of `App:Name` stay unchanged. Screen readers announce the link to the home page with the instance name while the text is hidden.
- Nothing configured keeps today's header.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `app-layout`: "Browser tab title" (the header shows the name unless turned off); new requirement "Instance name in the page header".

## Impact

- `AppOptions` (section `App`): `ShowNameInHeader`.
- `MainLayout.razor`: render the name only when the setting is on.
- Acceptance scenarios.
- Docs: `docs/get-started/configuration.md` (section "Instance").
