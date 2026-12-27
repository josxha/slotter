# Roles

A role bundles permissions. Users get permissions only through their roles. Roles are managed under **Users and roles → Roles**: "Manage roles" creates, changes and deletes roles, "Manage role members" adds and removes their members.

## Built-in roles

Two roles always exist. Their names cannot be changed and they cannot be deleted or copied.

- **Administrator** holds every permission; its permissions cannot be changed. Only administrators can add or remove its members, and the last active administrator cannot be removed.
- **Signed-in users** is held by everyone who is signed in, including accounts created later. It starts without permissions. Give it permissions to grant them to all users at once, for example "Book resources" so that new users can book right after their first sign-in. It has no member list.

## Create or edit a role

1. Select **New role**, an existing role, or **Copy** on one.
2. Enter a unique name and check the permissions. Each permission shows a description; they are grouped into bookings, resources, users and roles, and system.
3. Save, then add members: search users by name, user name or email.

You can only create, change or delete a role, or change its members, if you hold every permission of that role yourself. This keeps users from granting more than they have. Roles without permissions, such as roles that give access to a device, can be granted by anyone with "Manage role members".

A role cannot be deleted while resources, option values or upcoming events depend on it; the message names them. Members keep the permissions of their other roles.

## View as roles or as a user

To check what a role or a user can see and do, choose **View as** in the user menu.

- "View as roles" shows Slotter with the permissions and access of one or more selected roles, plus **Signed-in users**. Your name, bookings and registrations stay yours.
- "View as users" shows Slotter as another user sees it, including their bookings. **View as this user** in the user form starts it directly.

You can only view as roles or users whose permissions you hold, and only with roles you are a member of or may add members to; only administrators view as administrators. In a view you act with its permissions; in a view as a user, bookings and registrations are made in that user's name. A banner at the top shows the view until you select **End view**. Profile and account pages are not available in a view. The view ends when you sign out or as soon as it is no longer allowed, for example when the viewed account is deactivated. Start and end are recorded in the event log.

## Rules

[Access control spec](https://github.com/josxha/slotter/blob/main/openspec/specs/access-control/spec.md), [role management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/role-management-ui/spec.md), [view as spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-view-as/specs/view-as/spec.md), [view as UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-view-as/specs/view-as-ui/spec.md).
