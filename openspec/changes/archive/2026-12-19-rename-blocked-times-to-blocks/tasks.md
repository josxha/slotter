## 1. Texts and URL

- [x] 1.1 Rename "blocked time(s)" to "block(s)" in `AppStrings.resx` and "Sperrzeit(en)" to "Sperrung(en)" in `AppStrings.de.resx`; verify no resx value contains the old terms (`grep`)
- [x] 1.2 Change the routes of the block pages and the navigation link from `/blocked-times` to `/blocks`, including links from other pages (events, booking page); verify by the bUnit tests of these pages and the scenario "Entry shown" of block-management-ui
- [x] 1.3 Note in the summaries of `BlockedTime` and `BlockedTimeService` that the UI calls them blocks

## 2. Acceptance tests

- [x] 2.1 Rename feature scopes, `ListSteps` mapping and `covered-scenarios.txt` entries to `blocks` and `block-management-ui`; reword step bindings to the new scenario texts; verify that the acceptance build lists no unbound covered scenario
- [x] 2.2 `SlotterDriver.Permission` resolves a spec permission name through its English UI text; `AccessControlSteps.SpecPermissions` lists "Manage blocks"; verify by "Every permission offered" and the "Without permission" scenarios of block-management-ui and event-management-ui
- [x] 2.3 Run the changed scenarios of block-management-ui, blocks, booking-ui, booking-calendar and events locally

## 3. Docs

- [x] 3.1 Rename `docs/features/blocked-times.md` to `blocks.md` and update its text, spec links, `zensical.toml` navigation, `docs/features/roles.md`, `docs/features/index.md`, README feature list and `docs/index.md` cards; verify by the strict docs build

## Workflow follow-up

- After human approval: archive the change (retires `blocked-times` and `blocked-time-management-ui`), point doc spec links to `openspec/specs/`.
- After archiving: replace "blocked times" in the Purpose of `openspec/specs/booking-calendar/spec.md` (deltas do not reach it) and point the spec link of decision 026 in `docs/development/decisions.md` to `openspec/specs/blocks/spec.md` (link fix only).
