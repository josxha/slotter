# Users

Create and manage accounts under **Users and roles → Users** with the permission "Manage users".

![User list with sign-in method, roles, status and last activity](../images/screenshots/users.png){ .screenshot }

## Find an account

Search by user name, name, email or user attribute, and filter by status. The list shows each account's sign-in method, roles and last activity.

## Create an account

1. Select **New user** and enter user name, email and the additional fields the instance defines, e.g. a student number.
2. Send an invitation email with a link to set a password, or set a password yourself.
3. Select roles, if you hold "Manage role members".
4. Save.

## Account actions

| Action | Effect |
|---|---|
| Send set-password email | Sends a link to set a new password. |
| Set password | Sets a new password without email. |
| Deactivate, Reactivate | Blocks or allows sign-in. |
| View as this user | Shows Slotter as this user sees it, with "View as users" (see [View as roles or as a user](roles.md#view-as-roles-or-as-a-user)). |
| Delete | Deletes the account. Past bookings and registrations are kept anonymized or deleted, as you choose. |

Accounts from LDAP or an organization provider keep the data from there; it cannot be changed in Slotter.

You can change another account only if you hold every permission it has. Accounts of administrators are managed only by administrators.

Users can delete their own account on their profile page. Inactive accounts can be removed in bulk with [Data cleanup](data-cleanup.md).

## Rules

[User management spec](https://github.com/josxha/slotter/blob/main/openspec/specs/user-management/spec.md), [user management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/user-management-ui/spec.md), [user attributes spec](https://github.com/josxha/slotter/blob/main/openspec/specs/user-attributes/spec.md).
