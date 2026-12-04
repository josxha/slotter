# Users

Page `/users` (menu *Administration → Users*) needs permission `ManageUsers` (decision 019). Holders can edit every account, including their own.

## List

- Search by user name, email or name.
- Filter by status: all, active, deactivated.

## Create an account

1. *New user*: user name and email are required.
2. Choose the access:
   - *Send invitation*: no password is set. The user gets an email with a link to set a password. The link is valid for one day. Requires email (see [Email](email.md)).
   - *Set password*: no email is sent. Pass the password on yourself.
3. Select roles (only with `ManageRoles`).

If the invitation cannot be sent, the account is still created. Send it again with *Send set-password email*.

## Account actions

| Action | Effect |
|---|---|
| Send set-password email | Sends a link to set a new password. The current password stays valid until then. |
| Set password | Sets a new password. No email is sent. |
| Deactivate | Blocks sign-in. A signed-in user is signed out within about one minute. |
| Reactivate | Allows sign-in again. |
| Delete | Deletes the account. Choose whether data owned by the user (e.g. bookings) is deleted or kept. |

You cannot deactivate or delete your own account. The last active administrator cannot be deactivated, deleted or removed from the role. Accounts from LDAP or OIDC keep name and email read-only; password actions are not available for them.

## Permission subset rule

You can only assign a role, or act on another account (user name, email, password, deactivate, delete), if you hold every permission of that role or account. Accounts of administrators can only be changed this way by administrators. Name, office, title and phone can be changed on every account. This prevents gaining permissions through user or role management.

All actions are recorded in the event log.
