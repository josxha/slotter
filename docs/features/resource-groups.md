# Resource groups

Every resource belongs to a group, e.g. "3D printing" or "Laser cutting". The group holds the booking settings of its resources, so they are set once. When booking, users can choose **any** resource of a group and get whichever is free. Groups are managed under **Resources → Resource groups** with the permission "Manage resources".

- A group has a unique name and an optional description.
- A group sets the defaults for price, slot length, minimum duration, buffers, cancellation deadline, booking horizon, opening hours, end of booking, booking access and [lending](lending.md). A new group starts with standard values; it needs a default schedule.
- Booking access of a group is all signed-in users, or holders of selected roles.
- Changing a group setting applies to every resource of the group that does not override it.
- A resource can override single settings in the [resource form](resources.md).
- A group can have [booking fields](booking-fields.md) assigned that apply to all its resources.
- A group with resources cannot be deleted; the message names the resources.

## Rules

[Resource groups spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resource-groups/spec.md).
