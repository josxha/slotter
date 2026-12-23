## Why

An event can grant only one role on completion. When an introduction qualifies participants for several roles (e.g. a general workshop role and a machine role), staff add the further roles to each participant by hand (issue #165).

## What Changes

- An event with registration on has zero or more completion roles instead of at most one.
- Completion roles: only holders pass them on. Holding the same permissions through other roles does not count, because roles without permissions still grant access to resources and role schedules.
- Role and user pages: the permission rule stays (no admin escalation, machine roles can be granted manually). In addition, members of roles used by resources (booking access, role schedule) or option values are changed only by holders of the role or members of `Administrator`.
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
- `access-control`: "Delete a role" refers to completion roles; an ended event loses only the deleted role. New requirement "Members of device roles": member changes of roles used by resources or option values also require holding the role or `Administrator`.
- `user-management`: "Role assignment on accounts" refers to the combined rule.
- `user-management-ui`: "Create form" offers only roles whose members the user may change.
- `role-management-ui`: "Manage members of a role" hides member actions for device roles the user does not hold.

## Impact

- Data model: completion roles move from `Events.CompletionRoleId` to a join table; EF Core migration copies existing values.
- Backups: exported columns change, so the backup format version rises to 2 with an upgrade step.
- `EventService` (validation, save, read model), `EventRegistrationService` (completion), `RoleService` (role usage, member checks), `UserAdminService`, `EventHistory`, `EventEdit.razor`, `RoleEdit.razor`, `UserEdit.razor`.
- Unit tests, acceptance step bindings, `covered-scenarios.txt`.
- Docs: `docs/features/events.md`.
