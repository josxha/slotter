## Why

An event can grant only one role on completion. When an introduction qualifies participants for several roles (e.g. a general workshop role and a machine role), staff add the further roles to each participant by hand (issue #165).

## What Changes

- An event with registration on has zero or more completion roles instead of at most one.
- Marking a participant as completed adds every completion role they do not hold yet. If the acting user lacks a permission of any of these roles, the whole mark is rejected and no role is added.
- Saving checks each newly selected completion role: not `Administrator`, and the acting user holds all its permissions.
- Removing the completion mark keeps all roles (unchanged).
- Deleting a role used as completion role by an ended event removes it from that event's completion roles; upcoming events still block the deletion.
- Existing events keep their single completion role.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `event-registration`: "Registration settings", "Completion role", "Event changes and registrations" and "Completion" change from one completion role to several.
- `event-registration-ui`: "Registration settings in the event form" offers several completion roles.
- `access-control`: "Delete a role" refers to completion roles; an ended event loses only the deleted role.

## Impact

- Data model: completion roles move from `Events.CompletionRoleId` to a join table; EF Core migration copies existing values.
- Backups: exported columns change, so the backup format version rises to 2 with an upgrade step.
- `EventService` (validation, save, read model), `EventRegistrationService` (completion), `RoleService` (role usage), `EventHistory`, `EventEdit.razor`.
- Unit tests, acceptance step bindings, `covered-scenarios.txt`.
- Docs: `docs/features/events.md`.
