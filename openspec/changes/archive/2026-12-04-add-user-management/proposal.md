# Proposal

## Why

Accounts are created only by self-registration, LDAP or (later) OIDC sign-in. Operators cannot create local accounts for test users, guests or development, cannot correct profile data and cannot delete accounts without database access. The legacy system (Booked Scheduler) required the administrator to set a password and mailed it in plain text.

## What Changes

- **Permission** "manage users" in the catalog.
- **User list** with search and login method.
- **Create local accounts**: user name, email, first and last name, office, title, phone, roles, and either a password or an invitation email with a link to set a password. With a password no email is sent.
- **Edit accounts**: profile fields of local accounts; profile of LDAP/external accounts is read-only because sign-in overwrites it.
- **Password actions** for local accounts: send a set-password email (invitation template) or set a new password directly. No password is ever sent by email.
- **Delete accounts** permanently after confirmation, with the choice whether the user's bookings are deleted or kept without owner. Bookings do not exist yet; the choice is passed to deletion participants that later features register.
- **Deactivate and reactivate accounts**: deactivated users cannot sign in (message on the sign-in page) and are signed out within one minute.
- **Scope**: "manage users" changes profiles of all accounts. Password, deactivate and delete only on accounts whose permissions the actor holds. No deletion or deactivation of the own account; last administrator rule stays.
- **Role assignment in the user form** with "manage roles".
- **No permission gain through roles** (`access-control`): a role can only be created, changed, deleted, assigned or removed by users who hold all its permissions.
- **Events** for account changes by administrators.
- Out of scope: CSV import/export, custom attributes, user groups, bookings.

## Capabilities

### New Capabilities
- `user-management`: Rules for creating, changing and deleting accounts by authorized users, invitation and set-password emails, deletion participants.
- `user-management-ui`: User list, user form, password actions, delete dialog, navigation entry, localization.

### Modified Capabilities
- `access-control`: requirement "Administrator membership changed by administrators only" generalized to "only pass on permissions you hold". The capability exists only in the unarchived change `add-role-management`; that change must be archived first. The permission catalog is extended by a constant, as done by `add-event-log`.

## Impact

- New: `Slotter/Users` (`UserAdminService`, `IUserDeletionParticipant`), pages in `Slotter/Components/Pages/Users`, resx strings (en, de), `AdminNavGroup` entry.
- `Permissions.ManageUsers`; event types `Users.*` with resx templates.
- Depends on `add-email-sending` (PR #10): `IAccountEmailSender.SendInvitationAsync`, `App:PublicUrl`.
- `ApplicationUser.IsDeactivated` (migration `AddUserDeactivation`); phone uses Identity's `PhoneNumber`.
- `SlotterSignInManager`, `Login.razor`, `ExternalLogin.razor`, revalidation interval for sign-out of deactivated users.
- Tests in `Slotter.Tests`; decision entry in `docs/development/decisions.md`.
