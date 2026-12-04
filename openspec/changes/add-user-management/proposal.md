# Proposal

## Why

Accounts are created only by self-registration, LDAP or (later) OIDC sign-in. Operators cannot create local accounts for test users, guests or development, cannot correct profile data and cannot delete accounts without database access. The legacy system (Booked Scheduler) required the administrator to set a password and mailed it in plain text.

## What Changes

- **Permission** "manage users" in the catalog.
- **User list** with search and login method.
- **Create local accounts**: user name, email, first and last name, office, title, phone, optional password, roles. Without password the user always receives an invitation email with a link to set a password. With password the invitation email (sign-in link, no password) is optional, default on.
- **Edit accounts**: profile fields of local accounts; profile of LDAP/external accounts is read-only because sign-in overwrites it.
- **Password actions** for local accounts: send a set-password email (invitation template) or set a new password directly. No password is ever sent by email.
- **Delete accounts** permanently after confirmation, with the choice whether the user's bookings are deleted or kept without owner. Bookings do not exist yet; the choice is passed to deletion participants that later features register.
- **Protection**: no deletion of the own account; only administrators change or delete members of `Administrator`; last administrator rule stays.
- **Role assignment in the user form** for users who also hold "manage roles".
- **Events** for account changes by administrators.
- Out of scope: deactivating or locking accounts, CSV import/export, custom attributes, user groups, bookings.

## Capabilities

### New Capabilities
- `user-management`: Rules for creating, changing and deleting accounts by authorized users, invitation and set-password emails, deletion participants.
- `user-management-ui`: User list, user form, password actions, delete dialog, navigation entry, localization.

### Modified Capabilities
- None. The permission catalog of `access-control` is extended by adding a constant, as done by `add-event-log`.

## Impact

- New: `Slotter/Users` (`UserAdminService`, `IUserDeletionParticipant`), pages in `Slotter/Components/Pages/Users`, resx strings (en, de), `AdminNavGroup` entry.
- `Permissions.ManageUsers`; event types `Users.*` with resx templates.
- Depends on `add-email-sending` (PR #10): `IAccountEmailSender.SendInvitationAsync`, `Email:LinkBaseUrl`.
- `ApplicationUser` gets no new column; phone uses Identity's `PhoneNumber`. No migration expected.
- Tests in `Slotter.Tests`; decision entry in `docs/decisions.md`.
