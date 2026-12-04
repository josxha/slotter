# Design

## Context

- Accounts: `ApplicationUser : IdentityUser` with `LoginMethod` (Password, Ldap; a later change adds OIDC), `FirstName`, `LastName`, `Office`, `Title`. `SlotterUserManager` makes the first account administrator, keeps one administrator, records `AccountCreated`/`AccountDeleted`, and skips recording inside a caller-owned transaction.
- `RequireConfirmedAccount = true`. LDAP accounts are created with confirmed email and their profile is overwritten on every sign-in.
- Permissions: catalog in `Permissions.cs`, roles via `RoleService` (records role events, enforces `Administrator` rules).
- Email (`add-email-sending`, PR #10): `IAccountEmailSender.SendInvitationAsync(user, email, setPasswordLink?)`, returns false on failure and records `Email.DeliveryFailed`. Links are rebased on `App:PublicUrl`. `/account/reset-password?code=<base64url token>` sets a password; the user enters the email address.
- No bookings exist.

## Goals / Non-Goals

**Goals:**
- Local accounts for tests, guests and development without database access.
- No password ever leaves Slotter by email.
- Deletion choice for owned data that later features (bookings) can honor without changing user management.

**Non-Goals:**
- Bulk actions, import/export, custom attributes.
- Changing profile data of LDAP or external accounts.

## Decisions

### D1 Service with actor
`Slotter/Users/UserAdminService` (scoped) with methods `ListAsync`, `GetAsync`, `CreateAsync`, `UpdateAsync`, `SetPasswordAsync`, `SendSetPasswordEmailAsync`, `DeleteAsync`, each taking the acting `ClaimsPrincipal`. Every method checks `ManageUsers` through `IAuthorizationService`, then the protection rules. Results use a `UserResult(Errors, Id, EmailSent)` record with issue codes, like `RoleResult`. Pages only render and call the service.

### D2 Account without password and invitation link
With "send invitation" create calls `UserManager.CreateAsync(user)` without password; `PasswordHash` stays null, password sign-in fails until a password is set. The set-password link is `account/reset-password?code=<Base64Url(GeneratePasswordResetTokenAsync)>`, the existing reset page. Email is set confirmed so "forgot password" also works for such accounts.
- Token lifetime is the Identity default (1 day), shared with password reset. An expired invitation is renewed with "Send set-password email".
- Alternative: own invitation token with longer lifetime. Rejected: second token provider and page for little gain.
- Alternative: random password mailed to the user. Rejected by requirement (no password by email).

### D3 Transactions and events
`CreateAsync` creates the account in one transaction; `SlotterUserManager` does not record inside it. After commit the service assigns the selected roles through `RoleService` (same subset checks and events as the role page), sends the invitation if chosen, then records `AccountCreated` with actor and details `Method`, `Invitation` (sent / failed / none). A failed email does not roll back the account.
`DeleteAsync` opens a transaction, calls all `IUserDeletionParticipant`s, then `UserManager.DeleteAsync`. `SlotterUserManager.DeleteAsync` gets the same caller-transaction handling as `CreateAsync` (last-administrator check without own transaction, no recording); the service records `AccountDeleted` with `OwnedData` (deleted / kept) after commit.

### D4 Deletion participants
`IUserDeletionParticipant { Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct); }`, registered in DI, called with the transaction's context. None exists yet. The bookings feature registers one that deletes bookings or sets their owner to null with a name snapshot. The dialog offers the choice already, so later features need no UI change.

### D5 Event types
Category `Authentication` (account lifecycle stays in one category): existing `AccountCreated`, `AccountDeleted`; new `AccountChanged` (detail `Fields`), `PasswordSetByAdmin`, `SetPasswordEmailSent`, `AccountDeactivated`, `AccountReactivated`. New detail keys `Invitation`, `Fields`, `OwnedData`. Resx templates `Event_Authentication_<Type>` (en, de).

### D6 Scope rules
- Permission subset check: `PermissionStore` returns the effective permissions of a user (all for `Administrator`). `RoleRules.CanPassOn(actorPermissions, rolePermissions)` = subset test; pure function, unit-tested.
- `RoleService`: `SaveAsync` checks old and new permission sets, `DeleteAsync`, `AddMemberAsync`, `RemoveMemberAsync` check the role's permissions. Replaces the special case "`Administrator` members only by administrators", which follows from the rule. New issue code `MissingPermissions`.
- `UserAdminService`: profile changes need "manage users" only. Changing user name or email of another account, password actions, deactivate, reactivate and delete also need `CanPassOn(actor, target)`; otherwise a "manage users" holder could take over a more privileged account by setting its password or by changing its email and using "forgot password". Accounts of administrators need an administrator as actor, consistent with `Administrator` membership. A changed user name or email of another account updates the security stamp, which invalidates reset tokens sent to the old address.
- Last administrator: `AdministratorQueries.AnyActiveAdministratorAsync` counts only members that are not deactivated. Used for deactivate, delete (`SlotterUserManager`) and role removal (`RoleService`); deactivated administrators cannot be reactivated without an active one.
- Roles in the user form need "manage roles" and go through `RoleService` (its checks and events apply).
- Own account: no delete, no deactivate (prevents lock-out).

### D7 Deactivation
- New column `ApplicationUser.IsDeactivated` (bool, default false). Alternative: Identity lockout with `LockoutEnd = DateTimeOffset.MaxValue`. Rejected: the sign-in page would show the temporary lockout message, and failed-attempt lockout and deactivation would overwrite each other.
- Sign-in: `SlotterSignInManager.CanSignInAsync` returns false for deactivated users, so password, LDAP, external and 2FA sign-ins end as `NotAllowed`. `Login.razor` and `ExternalLogin.razor` check `IsDeactivated` for `NotAllowed` and show "account deactivated" instead of the email-confirmation text. Failed attempt recorded as `SignInFailed` with reason `Deactivated`. Identity checks `CanSignInAsync` before the password, so `SlotterSignInManager.PasswordSignInAsync` checks the password of a deactivated account first and returns the generic failure for a wrong one; otherwise the message would reveal that the account exists and is deactivated.
- Sign-out: deactivation updates the security stamp. `SecurityStampValidatorOptions.ValidationInterval` and the circuit revalidation interval drop from 30 to 1 minute; `ValidateSecurityStampAsync` in both paths also rejects deactivated users. Cost: one user query per minute and circuit or cookie, acceptable at this scale.
- Events `AccountDeactivated`, `AccountReactivated` (category `Authentication`).

### D8 Fields
Phone uses `IdentityUser.PhoneNumber`; no migration. User name and email unique via Identity (`RequireUniqueEmail = true` if not set yet). Lengths follow Identity defaults (256).

### D9 UI
`/users` list (server-side `MudTable`, search with `UserSearch.Matching`), `/users/new` and `/users/{id}` form in `Slotter/Components/Pages/Users`, dialogs for set password and delete. Navigation entry under "Administration" with `ManageUsers`.

## Risks / Trade-offs

- Invitation expires after 1 day → administrator resends; message on the reset page already explains invalid tokens.
- Delete choice has no effect until bookings exist → documented in the dialog hint only once bookings exist; tests use a fake participant.
- Depends on PR #10 → branch is rebased on `main` after #10 is merged.
