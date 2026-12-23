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
- **Save check:** only roles not in the stored set are checked (exists, not `Administrator`, actor can pass on). All problems use field `EventFields.CompletionRole`, so the form shows them at the selection. Problem codes stay.
- **Completion:** in the same transaction, load the event's completion roles the participant lacks, check the actor against the union of their permissions, reject with `CompletionRoleMissingPermissions` before adding any, else add all. One `MemberAdded` business event per added role, as today for one.
- **History:** the `CompletionRole` field lists role names sorted, like registration roles.
- **Form:** multi-select of roles the user may pass on, plus roles already selected (as today for the single select).
- **Backups:** the column snapshot test forces format version 2. Upgrade step from 1: a `Events` record with `CompletionRoleId` emits the event row without the column; the role row has to become an `EventCompletionRoles` record. `IBackupUpgrade.Upgrade` returns one record, so it gets an overload or a changed signature returning several records (`IEnumerable<BackupRecord>`); all existing steps (none yet) are unaffected.

## Risks / Trade-offs

- [Upgrade interface change] → No upgrade steps exist yet; cover the step with a test restoring a v1 file with a completion role.
- [Union permission check rejects the whole mark] → Intended: partial grants would leave participants half-qualified; the message names the reason.

## Migration Plan

Automatic on start (EF migration). Rollback by down migration keeps one role per event.
