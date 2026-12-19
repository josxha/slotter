## Why

"Blocked time" stresses the time span, while users think of the resource being blocked. The term is long in navigation, titles and buttons (#153).

## What Changes

- The term "blocked time" becomes "block" everywhere: UI texts, specs and documentation. German UI texts say "Sperrung" / "Sperrungen" instead of "Sperrzeit" / "Sperrzeiten".
- **BREAKING**: the page moves from `/blocked-times` to `/blocks`. Old links and bookmarks no longer work.
- The permission is shown as "Manage blocks". Roles keep it; no role needs to be changed.
- Requirements and scenarios keep their rules; only wording, names and URLs change.

## Capabilities

### New Capabilities

- `blocks`: replaces `blocked-times` with the same requirements under the term "block".
- `block-management-ui`: replaces `blocked-time-management-ui` with the same requirements, URL `/blocks` and permission "Manage blocks".

### Modified Capabilities

- `blocked-times`: all requirements removed (moved to `blocks`).
- `blocked-time-management-ui`: all requirements removed (moved to `block-management-ui`).
- `app-layout`, `backups`, `backup-management-ui`, `booking-calendar`, `booking-emails`, `booking-ui`, `bookings`, `data-cleanup`, `data-cleanup-ui`, `event-management-ui`, `events`, `resources`: requirements that mention blocked times use "block"; four requirements are renamed; six requirements with renamed scenarios are replaced under a new name.

## Impact

- UI texts in `AppStrings.resx` and `AppStrings.de.resx`; page routes and navigation link.
- Acceptance tests: step bindings, feature scopes and `covered-scenarios.txt` follow the new wording and capability names.
- Docs: feature page, roles, backups and other feature pages that mention blocked times, feature index, README, architecture overview.
