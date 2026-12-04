# Users

Create and manage accounts. Path: **Administration → Users** (`/users`). Needs the permission "Manage users".

## Find an account

Search by user name, name or email. Filter by status: all, active, deactivated.

## Create an account

1. Select **New user** and enter user name and email.
2. Choose the access:
    - **Send invitation**: the user gets an email with a link to set a password. Requires email (see [Email](../operations/email.md)).
    - **Set password**: no email is sent. Pass the password on yourself.
3. With "Manage roles", select the roles.
4. Save. A message states whether the email was sent. If it failed, use **Send set-password email** later.

## Account actions

Open an account to use the actions below the form:

| Action | Effect |
|---|---|
| Send set-password email | Sends a link to set a new password. The current password stays valid until then. |
| Set password | Sets a new password. No email is sent. |
| Deactivate | Blocks sign-in. A signed-in user is signed out within about one minute. |
| Reactivate | Allows sign-in again. |
| Delete | Deletes the account. Choose whether data owned by the user (e.g. bookings) is deleted or kept. |

Accounts from LDAP or another sign-in provider keep their profile read-only.

!!! note
    You can change user name, email, password and status of another account only if you hold every permission of that account. Accounts of administrators are managed only by administrators.

## Rules

[user management spec](https://github.com/josxha/slotter/blob/main/openspec/specs/user-management/spec.md), [user management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/user-management-ui/spec.md), [access-control spec](https://github.com/josxha/slotter/blob/main/openspec/specs/access-control/spec.md).
