## Why

An event can grant only one role on completion. When an introduction qualifies participants for several roles (e.g. a general workshop role and a machine role), staff add the further roles to each participant by hand (issue #165).

## What Changes

- An event with registration on has zero or more completion roles instead of at most one.
- Only holders of a role pass it on. Holding the same permissions through other roles no longer counts, because roles without permissions still grant access to resources and role schedules.
- Saving checks each newly added completion role: not `Administrator`, held by the acting user and by the event's responsible user. A new responsible user must hold all completion roles.
- Marking a participant as completed adds every completion role they do not hold yet. The acting user must hold each of these roles; otherwise the whole mark is rejected and no role is added.
- Removing the completion mark keeps all roles (unchanged).
- Deleting a role used as completion role by an ended event removes it from that event's completion roles; upcoming events still block the deletion.
- Existing events keep their single completion role.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `event-registration`: "Registration settings", "Completion role", "Event changes and registrations" and "Completion" change from one completion role to several; passing on requires holding the role.
- `event-registration-ui`: "Registration settings in the event form" offers several completion roles, only roles the user holds.
- `access-control`: "Delete a role" refers to completion roles; an ended event loses only the deleted role.

## Impact

- Data model: completion roles move from `Events.CompletionRoleId` to a join table; EF Core migration copies existing values.
- Backups: exported columns change, so the backup format version rises to 2 with an upgrade step.
- `EventService` (validation, save, read model), `EventRegistrationService` (completion), `RoleService` (role usage), `EventHistory`, `EventEdit.razor`.
- Unit tests, acceptance step bindings, `covered-scenarios.txt`.
- Docs: `docs/features/events.md`.
