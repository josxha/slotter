# Design

## Context

- Accounts: `ApplicationUser : IdentityUser` with `LoginMethod` (Password, Ldap; OIDC adds a value in UC07), `FirstName`, `LastName`, `Office`, `Title`. `SlotterUserManager` makes the first account administrator, keeps one administrator, records `AccountCreated`/`AccountDeleted`, and skips recording inside a caller-owned transaction.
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
- Deactivating or locking accounts, bulk actions, import/export, custom attributes.
- Changing profile data of LDAP or external accounts.

## Decisions

### D1 Service with actor
`Slotter/Users/UserAdminService` (scoped) with methods `ListAsync`, `GetAsync`, `CreateAsync`, `UpdateAsync`, `SetPasswordAsync`, `SendSetPasswordEmailAsync`, `DeleteAsync`, each taking the acting `ClaimsPrincipal`. Every method checks `ManageUsers` through `IAuthorizationService`, then the protection rules. Results use a `UserResult(Errors, Id, EmailSent)` record with issue codes, like `RoleResult`. Pages only render and call the service.

### D2 Account without password and invitation link
Create calls `UserManager.CreateAsync(user)` without password; `PasswordHash` stays null, password sign-in fails until a password is set. The set-password link is `account/reset-password?code=<Base64Url(GeneratePasswordResetTokenAsync)>`, the existing reset page. Email is set confirmed so "forgot password" also works for such accounts.
- Token lifetime is the Identity default (1 day), shared with password reset. An expired invitation is renewed with "Send set-password email".
- Alternative: own invitation token with longer lifetime. Rejected: second token provider and page for little gain.
- Alternative: random password mailed to the user. Rejected by requirement (no password by email).

### D3 Transactions and events
`CreateAsync` creates the account and assigns roles in one transaction; `SlotterUserManager` does not record inside it. After commit the service records `AccountCreated` with actor and details `Method`, `Invitation` (sent / not sent / not requested), then sends the email. A failed email does not roll back the account.
`DeleteAsync` opens a transaction, calls all `IUserDeletionParticipant`s, then `UserManager.DeleteAsync`. `SlotterUserManager.DeleteAsync` gets the same caller-transaction handling as `CreateAsync` (last-administrator check without own transaction, no recording); the service records `AccountDeleted` with `OwnedData` (deleted / kept) after commit.

### D4 Deletion participants
`IUserDeletionParticipant { Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct); }`, registered in DI, called with the transaction's context. None exists yet. The bookings feature registers one that deletes bookings or sets their owner to null with a name snapshot. The dialog offers the choice already, so later features need no UI change.

### D5 Event types
Category `Authentication` (account lifecycle stays in one category): existing `AccountCreated`, `AccountDeleted`; new `AccountChanged` (detail `Fields`), `PasswordSetByAdmin`, `SetPasswordEmailSent`. New detail keys `Invitation`, `Fields`, `OwnedData`. Resx templates `Event_Authentication_<Type>` (en, de).

### D6 Protection rules
- Own account: no delete.
- Target in `Administrator` and actor not in `Administrator`: update, password actions and delete rejected (otherwise a "manage users" holder could take over an administrator account).
- Roles in create/update: only with `ManageRoles`; changes go through `RoleService` (its rules and events apply, including `Administrator` only by administrators).
- Non-password login method (LDAP, OIDC; `ApplicationUser.IsExternallyManaged` from `add-oidc-sign-in` once merged): profile fields (incl. first name, last name, email) and password actions rejected.

### D7 Fields
Phone uses `IdentityUser.PhoneNumber`; no migration. User name and email unique via Identity (`RequireUniqueEmail = true` if not set yet). Lengths follow Identity defaults (256).

### D8 UI
`/users` list (server-side `MudTable`, search with `UserSearch.Matching`), `/users/new` and `/users/{id}` form in `Slotter/Components/Pages/Users`, dialogs for set password and delete. Navigation entry under "Administration" with `ManageUsers`.

## Risks / Trade-offs

- Invitation expires after 1 day → administrator resends; message on the reset page already explains invalid tokens.
- Delete choice has no effect until bookings exist → documented in the dialog hint only once bookings exist; tests use a fake participant.
- Depends on PR #10 → branch is rebased on `main` after #10 is merged.
