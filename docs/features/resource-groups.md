# Resource groups

Groups order and filter the resource list, e.g. "3D printing" or "Laser cutting". They grant no permissions; resources inherit only their [booking fields](booking-fields.md). Path: **Administration → Resource groups** (`/resource-groups`). Requires the permission "Manage resources".

## Create or edit a group

1. Open **Resource groups** and select **New group** or an existing group.
2. Enter a unique name and an optional description.
3. Optional: add **booking fields** asked for every resource of the group ([Booking fields and feedback](booking-fields.md)).
4. Save.

Assign a resource to a group in the [resource form](resources.md). A resource belongs to at most one group.

## Delete a group

Select the delete icon and confirm. A group with resources cannot be deleted; the error names the resources.

## Rules

[resource-groups spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resource-groups/spec.md).
