# Roles

A role bundles permissions. Users get permissions only through their roles. Roles are managed under **Users and roles → Roles**: "Manage roles" creates, changes and deletes roles, "Manage role members" adds and removes their members.

## Administrator

The built-in role "Administrator" holds every permission and cannot be changed or deleted. Only administrators can add or remove its members, and the last active administrator cannot be removed.

## Create or edit a role

1. Select **New role**, an existing role, or **Copy** on one.
2. Enter a unique name and check the permissions. Each permission shows a description; they are grouped into bookings, resources, users and roles, and system.
3. Save, then add members: search users by name, user name or email.

You can only create, change or delete a role, or change its members, if you hold every permission of that role yourself. This keeps users from granting more than they have. Roles without permissions, such as roles that give access to a device, can be granted by anyone with "Manage role members".

A role cannot be deleted while resources, option values or upcoming events depend on it; the message names them. Members keep the permissions of their other roles.

## Rules

[Access control spec](https://github.com/josxha/slotter/blob/main/openspec/changes/allow-multiple-completion-roles/specs/access-control/spec.md), [role management UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/allow-multiple-completion-roles/specs/role-management-ui/spec.md).
