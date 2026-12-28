# Resources

Resources are what users book: machines, rooms, equipment. They are managed under **Resources → Resources** with the permission "Manage resources".

![Resource list with groups, prices and opening hours](../images/screenshots/resources.png){ .screenshot }

## Settings of a resource

A resource takes its booking settings from its [resource group](resource-groups.md). The form shows the group's value for each setting. Turning on **Overrides …** for a setting, e.g. "Overrides price", sets a value for this resource only; turning it off returns to the group's value.

| Setting | Meaning |
|---|---|
| Name and group | The name users see, and the [resource group](resource-groups.md) it belongs to. |
| Instances | How many identical units can be booked at the same time, e.g. 2 printers of the same model. |
| Price | Per hour or per day, in the instance currency. 0 for free resources. |
| Slot length | Bookings start and end on this grid, e.g. every 30 minutes. With 1 day the resource is lent by the day. |
| Minimum duration | Shortest booking, e.g. 1 hour. |
| Buffer before and after | Time kept free around each booking, e.g. for cleaning. |
| Cancellation deadline | Until when users can cancel their own bookings, e.g. 1 day before the start. Without a deadline only staff can cancel. |
| Booking horizon | How far ahead a booking can start, e.g. 14 days. Empty means no limit. |
| Opening hours | The [schedule](opening-hours.md) in which the resource can be booked. Roles can get additional hours, e.g. staff in the evening. |
| End of booking | Whether a booking must end within the opening hours, may run past closing (e.g. a print job), or may end in a later opening (e.g. a loan over the weekend). |
| Booking access | All signed-in users, or holders of selected roles. |
| Options | [Options](resource-options.md) chosen when booking, e.g. "Material", optional or required. |
| Booking fields | [Questions](booking-fields.md) from the list of booking fields, asked when booking or as feedback. |

Name, instances, options and booking fields belong to the resource; all other settings come from the group unless overridden.

**Copy** on a resource starts a new resource with the same settings.

Each resource has an overview page in the [wiki](wiki.md#resource-pages) with its description, its rules and its pages.

## Who may book

Besides booking access, these permissions of a user's [roles](roles.md) decide what they may do:

| Permission | Effect |
|---|---|
| Book resources | Book resources with access for oneself. |
| Book for others | Book for any user with access, including oneself. Change own bookings; with "View bookings" also cancel and change bookings of other users. |
| View bookings | See all bookings with all details. |
| Book without access | With "Book for others": book for a user who has no access to the resource or an option value. |
| Ignore buffer times | Book into the buffer time of another booking, with a warning. |
| Ignore minimum duration | Book shorter than the minimum duration, with a warning. |
| Ignore booking horizon | Book further ahead than the booking horizon, with a warning. |

## Delete a resource

Deleting a resource asks for confirmation and names the number of affected bookings. Its bookings are deleted, and users of upcoming bookings get a cancellation email. Its [wiki](wiki.md) pages stay as top-level pages.

## Rules

[Resources spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resources/spec.md), [resource management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resource-management-ui/spec.md).
