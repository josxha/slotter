# Roles

A role bundles permissions. Users get permissions only through their roles. Roles are managed under **Users and roles → Roles** with the permission "Manage roles".

## Built-in roles

Two roles always exist. Their names cannot be changed and they cannot be deleted or copied.

- **Administrator** holds every permission; its permissions cannot be changed. Only administrators can add or remove its members, and the last active administrator cannot be removed.
- **Signed-in users** is held by everyone who is signed in, including accounts created later. It starts without permissions. Give it permissions to grant them to all users at once, for example "Book resources" so that new users can book right after their first sign-in. It has no member list.

## Create or edit a role

1. Select **New role**, an existing role, or **Copy** on one.
2. Enter a unique name and check the permissions. Each permission shows a description; they are grouped into bookings, resources, users and roles, and system.
3. Save, then add members: search users by name, user name or email.

You can only create, change or delete a role, or change its members, if you hold every permission of that role yourself. This keeps users from granting more than they have.

A role cannot be deleted while resources, option values or upcoming events depend on it; the message names them. Members keep the permissions of their other roles.

## Rules

[Access control spec](https://github.com/josxha/slotter/blob/main/openspec/specs/access-control/spec.md), [role management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/role-management-ui/spec.md); built-in roles: [access control changes](https://github.com/josxha/slotter/blob/main/openspec/changes/add-signed-in-users-role/specs/access-control/spec.md), [role management UI changes](https://github.com/josxha/slotter/blob/main/openspec/changes/add-signed-in-users-role/specs/role-management-ui/spec.md).
