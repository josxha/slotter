# Users

Create and manage accounts. Path: **Users and roles → Users** (`/users`). Needs the permission "Manage users".

## Find an account

Search by user name, name, email or user attribute. Filter by status: all, active, deactivated. Select the header of user name, name, email or last activity to sort by that column. The list shows the last activity of each account (sign-in or use of Slotter, at most one update per day). Inactive accounts can be removed in bulk with [Data cleanup](data-cleanup.md).

## Create an account

1. Select **New user** and enter user name and email. Fill in the user attributes the instance defines (e.g. student number); fields marked with `*` are required.
2. Choose the access:
    - **Send invitation**: the user gets an email with a link to set a password. Requires email (see [Email](../get-started/email.md)).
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
| Delete | Deletes the account. Choose whether the user's bookings and registrations are kept anonymized (default) or deleted. Upcoming bookings and registrations are always removed. The account's name is replaced by "deleted user" in the event log and event history. |

Accounts from LDAP or another sign-in provider keep their profile read-only. User attributes mapped from the provider are read-only too and show the provider below the field.

## Own profile

**Profile** (`/account/manage`) shows the user name, the name and the user attributes. Attributes the operator made editable can be changed there and are entered at registration. Defining attributes: [configuration](../get-started/configuration.md#user-attributes).

!!! note
    You can change user name, email, password and status of another account only if you hold every permission of that account. Accounts of administrators are managed only by administrators.

## Rules

[user management spec](https://github.com/josxha/slotter/blob/main/openspec/specs/user-management/spec.md), [user management UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/simplify-navigation/specs/user-management-ui/spec.md), [access-control spec](https://github.com/josxha/slotter/blob/main/openspec/changes/simplify-navigation/specs/access-control/spec.md), [user attributes spec](https://github.com/josxha/slotter/blob/main/openspec/specs/user-attributes/spec.md).
