## Why

An event can grant only one role on completion. When an introduction qualifies participants for several roles (e.g. a general workshop role and a machine role), staff add the further roles to each participant by hand (issue #165).

## What Changes

- An event with registration on has zero or more completion roles instead of at most one.
- Completion roles: only holders pass them on. Holding the same permissions through other roles does not count, because roles without permissions still grant access to resources and role schedules.
- New permission "Manage role members" for adding and removing members of roles; "Manage roles" keeps creating, changing and deleting roles. Roles with "Manage roles" get the new permission. The permission rule stays for both (only roles whose permissions you hold, so no path to `Administrator`); machine roles without permissions can be granted by hand.
- Saving checks each newly added completion role: not `Administrator`, held by the acting user and by the event's responsible user. A new responsible user must hold all completion roles.
- Marking a participant as completed adds every completion role they do not hold yet. The acting user does not need to hold these roles; they were checked when the event was saved.
- Removing the completion mark keeps all roles (unchanged).
- Deleting a role used as completion role by an ended event removes it from that event's completion roles; upcoming events still block the deletion.
- Existing events keep their single completion role.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `event-registration`: "Registration settings", "Completion role", "Event changes and registrations" and "Completion" change from one completion role to several; passing on requires holding the role.
- `event-registration-ui`: "Registration settings in the event form" offers several completion roles, only roles the user holds.
- `access-control`: "Delete a role" refers to completion roles; an ended event loses only the deleted role. "Administrator membership changed by administrators only" splits member changes into "Manage role members"; new requirement "Role member permission"; "Permission check on every access" uses another page in its scenario.
- `user-management`: "Role assignment on accounts" requires "Manage role members".
- `user-management-ui`: "Create form" shows the role selection with "Manage role members".
- `role-management-ui`: "Role list", "Create and edit a role" and "Manage members of a role" for users with only one of the two permissions.

## Impact

- Data model: role claims of "Manage roles" get "Manage role members" (migration). Completion roles move from `Events.CompletionRoleId` to a join table; EF Core migration copies existing values.
- Backups: exported columns change, so the backup format version rises to 2 with an upgrade step.
- `EventService` (validation, save, read model), `EventRegistrationService` (completion), `RoleService` (role usage, member checks), `UserAdminService`, `EventHistory`, `EventEdit.razor`, `RoleEdit.razor`, `UserEdit.razor`.
- Unit tests, acceptance step bindings, `covered-scenarios.txt`.
- Docs: `docs/features/events.md`.
