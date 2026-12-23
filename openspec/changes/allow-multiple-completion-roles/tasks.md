## 1. Data

- [ ] 1.1 Add `EventCompletionRole` (join table `EventCompletionRoles`, cascade on event and role delete), remove `Event.CompletionRoleId`, migration copying existing values; verify with `dotnet test Slotter.Tests` (model change).
- [ ] 1.2 Backup format version 2 with an upgrade step that turns `Events.CompletionRoleId` into `EventCompletionRoles` records; update the column snapshot and docs of the format; verify with a restore test of a v1 file.

## 2. Services

- [ ] 2.1 `EventService`: `CompletionRoleIds` in input and details; check only newly added roles; save the set; verify in `EventRegistrationServiceTests` ("Several completion roles", "Role with more permissions than the organizer").
- [ ] 2.2 `EventRegistrationService`: grant every missing completion role, reject the mark if the actor lacks a permission of any of them; verify in `EventRegistrationServiceTests` ("Several completion roles granted", "One of several roles with permissions the organizer lacks").
- [ ] 2.3 `RoleService` role usage and `EventHistory` read the join table; verify in `RoleServiceTests` and history tests ("Role used by an ended event").

## 3. UI

- [ ] 3.1 `EventEdit.razor`: multi-select for completion roles (en/de labels); verify in `EventEditPageTests` and acceptance scenario "No registration hides the settings".

## 4. Acceptance tests

- [ ] 4.1 Update step bindings for reworded steps ("message at the completion roles", "completion roles and the questions are not shown", "no longer has … as completion role"); bind the three new scenarios; update `covered-scenarios.txt`.

## 5. Docs

- [ ] 5.1 `docs/features/events.md`: an event can grant several roles on completion.
