## 1. Data

- [x] 1.1 Add `EventCompletionRole` (join table `EventCompletionRoles`, cascade on event and role delete), remove `Event.CompletionRoleId`, migration copying existing values; verify with `dotnet test Slotter.Tests` (model change).
- [x] 1.2 Backup format version 2 with an upgrade step that turns `Events.CompletionRoleId` into `EventCompletionRoles` records; update the column snapshot and docs of the format; verify with a restore test of a v1 file.

## 2. Services

- [x] 2.1 `EventService`: `CompletionRoleIds` in input and details; newly added roles must be held by actor and responsible user, all roles on a responsible change; role choices by membership; save the set; verify in `EventRegistrationServiceTests` ("Several completion roles", "Role without permissions the organizer does not hold", "Responsible user without the role").
- [x] 2.2 `EventRegistrationService`: grant every missing completion role without checking the actor; remove `CompletionRoleMissingPermissions`; verify in `EventRegistrationServiceTests` ("Several completion roles granted", "Completion role with permissions the organizer lacks").
- [ ] 2.4 Permission "Manage role members": constant, category, resx (en/de), policy for role pages; `RoleService` add/remove member and `UserAdminService` role assignment require it, `CanPassOn` stays; remove the device-role rule; migration and backup upgrade add the permission to roles with "Manage roles"; verify in `RoleServiceTests`, `UserAdminServiceTests`, `DatabaseMigrationTests`, `BackupServiceTests` ("Grant device access", "Members without member permission", "Existing role managers").
- [x] 2.3 `RoleService` role usage and `EventHistory` read the join table; verify in `RoleServiceTests` and history tests ("Role used by an ended event").

## 3. UI

- [x] 3.1 `EventEdit.razor`: multi-select for completion roles (en/de labels); verify in `EventEditPageTests` and acceptance scenario "No registration hides the settings".
- [ ] 3.2 Role pages and navigation for either permission; `RoleEdit.razor`: read-only name and permissions without "Manage roles", member actions only with "Manage role members"; `UserEdit.razor`: role selection with "Manage role members"; verify in `RoleEditPageTests`, `UserEditPageTests` and acceptance scenarios "Member manager opens a role", "Without member permission".

## 4. Acceptance tests

- [x] 4.1 Update step bindings for reworded steps and changed givens (organizer holds the completion role) ("message at the completion roles", "completion roles and the questions are not shown", "no longer has … as completion role"); bind the new scenarios; update `covered-scenarios.txt`.
- [ ] 4.2 Bind the new and changed access-control and role-management-ui scenarios; remove the device-role bindings.

## 5. Docs

- [x] 5.1 `docs/features/events.md`: an event can grant several roles on completion.
- [ ] 5.2 `docs/features/roles.md` and `users.md`: the two permissions; AGENTS.md: split unclear permissions.
