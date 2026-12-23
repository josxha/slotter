## Context

`Event.CompletionRoleId` holds at most one role (FK to `AspNetRoles`, `SetNull` on delete). `EventService.RegistrationProblemsAsync` checks the role when it differs from the stored one. `EventRegistrationService` adds the role on completion if the participant lacks it and the actor can pass it on. `RoleService` lists upcoming events using the role. Registration access roles already use a join table, `EventRegistrationRoles` (cascade on event and role delete).

## Goals / Non-Goals

**Goals:**

- Zero or more completion roles per event, checked and granted per role.
- Keep existing data and backups restorable.

**Non-Goals:**

- Ordering of completion roles.
- Removing roles when the completion mark is removed.

## Decisions

- **Join table `EventCompletionRoles` (EventId, RoleId)**, mirroring `EventRegistrationRoles`: key on both columns, cascade on event and role delete. Cascade on role delete replaces `SetNull`: deleting a role allowed by `RoleService` (no upcoming event uses it) drops it from ended events. Alternative (array column of role ids) rejected: no foreign key, so deleted roles would remain.
- **Migration** creates the table, copies non-null `CompletionRoleId` values with one `INSERT … SELECT` (`migrationBuilder.Sql`; EF has no data-copy operation), then drops the column. Down copies one role per event back.
- **Input and read model:** `EventRegistrationInput.CompletionRoleIds` and `EventDetails.CompletionRoleIds` (lists) replace the single id. Duplicates and blanks are removed before validation.
- **Membership instead of permissions:** passing on a role (completion roles, member changes in `RoleService` and the user form) checks `UserRoles` membership of the role, not `RoleRules.CanPassOn` on permissions. A shared `RoleRules.CanManageMembers(heldRoleIds, isAdministrator, roleId)` serves services and pages. Members of `Administrator` may change members of every role; they may not pass on a completion role they do not hold (Joscha). Creating roles, changing permissions and deleting keep `CanPassOn`. Rejection message for member changes: "you do not hold this role".
- **Save check:** roles not in the stored set are checked against actor and responsible user (exists, not `Administrator`, both hold it). If the responsible user changes, all roles are checked against the new one. All problems use field `EventFields.CompletionRole`, so the form shows them at the selection. `CompletionRoleMissingPermissions` becomes `CompletionRoleNotHeld` (en/de messages for the actor and for the responsible user).
- **Completion:** in the same transaction, add the event's completion roles the participant lacks; no check of the actor's roles or permissions. `RegistrationProblemCode.CompletionRoleMissingPermissions` and its resx entry are removed. One `MemberAdded` business event per added role, as today for one.
- **History:** the `CompletionRole` field lists role names sorted, like registration roles.
- **Form:** multi-select of roles the user holds, plus roles already selected. `EventRoleChoice.CanPassOn` becomes membership-based.
- **Backups:** the column snapshot test forces format version 2. Upgrade step from 1: a `Events` record with `CompletionRoleId` emits the event row without the column; the role row has to become an `EventCompletionRoles` record. `IBackupUpgrade.Upgrade` returns one record, so it gets an overload or a changed signature returning several records (`IEnumerable<BackupRecord>`); all existing steps (none yet) are unaffected.

## Risks / Trade-offs

- [Upgrade interface change] → No upgrade steps exist yet; cover the step with a test restoring a v1 file with a completion role.
- [Organizers with "Manage events" grant roles they do not hold when marking] → Intended: the roles were checked against creator and responsible user when saving.
- [Existing role managers lose member actions for roles they do not hold] → Intended; administrators add them to the roles they manage.
- [Administrators hold no other roles by default, so they cannot pass on roles they are not members of] → Intended by the membership rule; they add themselves to the role first.

## Migration Plan

Automatic on start (EF migration). Rollback by down migration keeps one role per event.
