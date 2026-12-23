## 1. Data

- [ ] 1.1 Add `EventCompletionRole` (join table `EventCompletionRoles`, cascade on event and role delete), remove `Event.CompletionRoleId`, migration copying existing values; verify with `dotnet test Slotter.Tests` (model change).
- [ ] 1.2 Backup format version 2 with an upgrade step that turns `Events.CompletionRoleId` into `EventCompletionRoles` records; update the column snapshot and docs of the format; verify with a restore test of a v1 file.

## 2. Services

- [ ] 2.1 `EventService`: `CompletionRoleIds` in input and details; newly added roles must be held by actor and responsible user, all roles on a responsible change; role choices by membership; save the set; verify in `EventRegistrationServiceTests` ("Several completion roles", "Role without permissions the organizer does not hold", "Responsible user without the role").
- [ ] 2.2 `EventRegistrationService`: grant every missing completion role without checking the actor; remove `CompletionRoleMissingPermissions`; verify in `EventRegistrationServiceTests` ("Several completion roles granted", "Completion role with permissions the organizer lacks").
- [ ] 2.4 Device roles need membership for member changes: `RoleService.CanChangeMembersAsync`, add/remove member, `UserAdminService` role assignment; verify in `RoleServiceTests`, `UserAdminServiceTests` ("Device role held", "Device role not held", "Administrator adds a member to a device role").
- [ ] 2.3 `RoleService` role usage and `EventHistory` read the join table; verify in `RoleServiceTests` and history tests ("Role used by an ended event").

## 3. UI

- [ ] 3.1 `EventEdit.razor`: multi-select for completion roles (en/de labels); verify in `EventEditPageTests` and acceptance scenario "No registration hides the settings".
- [ ] 3.2 `RoleEdit.razor`: hide member actions with hint for device roles not held; `UserEdit.razor`: only roles whose members the user may change are selectable; verify in `RoleEditPageTests`, `UserEditPageTests` and acceptance scenario "Role not held".

## 4. Acceptance tests

- [ ] 4.1 Update step bindings for reworded steps and changed givens (organizer holds the completion role) ("message at the completion roles", "completion roles and the questions are not shown", "no longer has … as completion role"); bind the new scenarios; update `covered-scenarios.txt`.

## 5. Docs

- [ ] 5.1 `docs/features/events.md`: an event can grant several roles on completion.
