# Roles

A role bundles permissions. Users get permissions only through the roles assigned to them. Path: **Users and roles → Roles** (`/roles`).

## Built-in role Administrator

- Holds every permission. Its name and permissions cannot be changed and it cannot be deleted.
- Only members of `Administrator` can add or remove its members.
- The last active member cannot be removed. Deactivated members do not count.

## Create or edit a role

1. Open **Roles** and select **New role**, an existing role, or **Copy** on a role that is not built in. A copy takes the permissions you hold, not the members, and the name with "(copy)".
2. Enter a unique name and check the permissions the role grants. Permissions are grouped into Bookings, Resources, Users and roles, and System; each shows a description.
3. Save.

Permissions that guard no page: "Book resources", "Book for others", "Book without access", "Ignore buffer times", "Ignore minimum duration", "View bookings" (see [Resources](resources.md#who-may-book)) and "Complete bookings" (see [Booking fields and feedback](booking-fields.md)). "Manage blocked times" guards [Blocked times](blocked-times.md) and "Manage events" guards [Events](events.md); both are independent of "Manage resources".

## Members

In the role form, search a user by user name, first name, last name, full name or email and select the result to add the user. Removing a member asks for confirmation. The member list shows 25 members per page by user name; **Search members** filters it by user name, name or email.

## Delete a role

The confirmation dialog shows how many members lose the role. Members keep the permissions of their other roles.

A role cannot be deleted while resources or option values restrict access to it, or while an event that has not ended uses it for registration access or as completion role. The message names them.

!!! note
    You can only create, change or delete a role, or change its members, if you hold every permission of the role. Permission checkboxes you do not hold are disabled.

## Rules

[access-control spec](https://github.com/josxha/slotter/blob/main/openspec/specs/access-control/spec.md), [role management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/role-management-ui/spec.md).
