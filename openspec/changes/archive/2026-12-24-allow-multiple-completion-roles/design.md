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
- **Membership for completion roles:** passing on a completion role checks `UserRoles` membership, not `RoleRules.CanPassOn`. Administrators need membership too (Joscha).
- **Permission split (Joscha, review):** new permission `ManageRoleMembers` ("Manage role members") for adding and removing members; `ManageRoles` keeps creating, changing and deleting roles. `RoleRules.CanPassOn` applies to both, so neither leads to `Administrator`. No special rule for device roles: whoever may change members may grant device access with roles without permissions. Role pages use a policy `ManageRolesOrMembers` (like `ManageOrRestoreBackups`); the navigation entry shows for either. `RoleEdit` shows name and permissions read-only without `ManageRoles` and hides member actions without `ManageRoleMembers`. The user form's role selection requires `ManageRoleMembers`.
- **Existing role managers:** a migration adds a `ManageRoleMembers` claim to every role with a `ManageRoles` claim. The backup upgrade from format 2 adds the same claim record to restored roles, so restoring an older backup does not take the member permission away.
- **Save check:** roles not in the stored set are checked against actor and responsible user (exists, not `Administrator`, both hold it). If the responsible user changes, all roles are checked against the new one. All problems use field `EventFields.CompletionRole`, so the form shows them at the selection. `CompletionRoleMissingPermissions` becomes `CompletionRoleNotHeld` (en/de messages for the actor and for the responsible user).
- **Completion:** in the same transaction, add the event's completion roles the participant lacks; no check of the actor's roles or permissions. `RegistrationProblemCode.CompletionRoleMissingPermissions` and its resx entry are removed. One `MemberAdded` business event per added role, as today for one.
- **History:** the `CompletionRole` field lists role names sorted, like registration roles.
- **Form:** multi-select of roles the user holds, plus roles already selected. `EventRoleChoice.CanPassOn` becomes membership-based.
- **Backups:** the column snapshot test forces format version 3 (version 2 added email templates). Upgrade step from 2: a `Events` record with `CompletionRoleId` emits the event row without the column; the role row has to become an `EventCompletionRoles` record. `IBackupUpgrade.Upgrade` returns one record, so it gets an overload or a changed signature returning several records (`IEnumerable<BackupRecord>`); the step from 1 returns its record unchanged.

## Risks / Trade-offs

- [Upgrade interface change] → No upgrade steps exist yet; cover the step with a test restoring a v1 file with a completion role.
- [Organizers with "Manage events" grant roles they do not hold when marking] → Intended: the roles were checked against creator and responsible user when saving.
- [A "Manage events" holder can mark their own registration completed and so get a completion role, also on events of others] → Accepted (decided in review): holders of "Manage events" are trusted.
- [Holders of "Manage role members" grant device access through roles without permissions] → Intended (Joscha): staff grant machine access by hand; no path to `Administrator` because of the permission rule.
- [Holders of "Manage resources" attach or detach any role on resources and option values, so they can give themselves device access] → Intended (decided in review): whoever manages devices decides who may use them.
- [Administrators hold no other roles by default, so they cannot pass on roles they are not members of] → Intended by the membership rule; they add themselves to the role first.

## Migration Plan

Automatic on start (EF migration). Rollback by down migration keeps one role per event.
