# Resources

Resources are what users book: machines, rooms, introductions. Path: **Resources → Resources** (`/resources`). Requires the permission "Manage resources".

## Create or edit a resource

1. Open **Resources** and select **New resource**, an existing resource, or **Copy** on a resource. A copy takes all settings, options, roles and booking fields and the name with "(copy)"; nothing is saved before you save.
2. Enter the data:

    | Field | Meaning |
    |---|---|
    | Name | Unique, at most 100 characters. |
    | Group | Optional [resource group](resource-groups.md) for ordering and filtering. |
    | Price | 0 or more, 2 decimals, in the instance currency (see [Configuration](../get-started/configuration.md)), **per hour** or **per day**. A day counts as 24 hours: a booking of 8 hours at 30.00 per day costs 10.00. |
    | Instances | Parallel bookings, 1–100. |
    | Slot length | Bookings start and end on this grid, counted from midnight. 5 minutes to 1 day, must divide 24 hours. With 1 day the resource is lent by the day, from midnight to midnight; its opening hours must then cover the whole day. |
    | Minimum duration | Multiple of the slot length, e.g. 1 day for loans. Empty = one slot. |
    | Buffer before, Buffer after | Time kept free before and after each booking, at most 1 day, multiple of the slot length. Default 0. |
    | Cancellation deadline | Time before the start until which users can cancel their own bookings, at most 365 days. Default 1 day. Empty = users cannot cancel; staff can. |

    Durations are entered as a number and a unit (minutes, hours or days) in one field. A saved value is shown in the largest unit that fits evenly.

3. Select the default opening hours and the booking end rule:
    - **Within opening hours**: the whole booking lies in the opening hours.
    - **End may exceed opening hours**: only the start must lie in the opening hours (e.g. a print job).
    - **End in a later opening**: start and end lie in opening hours, closed time in between is allowed (e.g. loans).
4. Optional: add **opening hours per role**. Holders of the role may also book in these hours. A booking must fit one applicable schedule; schedules are not combined.
5. Set **booking access** (see below).
6. Optional: add **options** (e.g. "Material") defined on the [options page](resource-options.md). Check **Required** if a value must be chosen when booking. Only one assigned option may contain values that replace the resource price.
    - **New option** creates an option in the form: enter its name and the values (Enter after each). It is created and assigned when you save the resource. Its values cost 0 and are usable by all; set prices and access on the options page.
7. Optional: add **booking fields** asked when booking or as feedback ([Booking fields and feedback](booking-fields.md)).
8. Save. Errors are shown at the fields; nothing is saved while errors exist.

## Who may book

- **Booking access** (per resource): all signed-in users, or holders of selected roles. A booking can only be made for a user with access.
- The following permissions are assigned on the [role pages](roles.md):

    | Permission | Effect |
    |---|---|
    | Book resources | Book resources with access for oneself. Without it, staff book for the user. |
    | Book for others | Includes "Book resources". Book any resource for a user with access. Change own bookings; cancel and change bookings of other users that one can see ("View bookings"). |
    | View bookings | List all bookings and open bookings of other users with all details ([Bookings](bookings.md#all-bookings)). |
    | Book without access | With "Book for others": book for a user without access to the resource or to a restricted option value. |
    | Ignore buffer times | Book into the buffer time of another booking; a warning is shown. |
    | Ignore minimum duration | Book shorter than the minimum duration; a warning is shown. |

- `Administrator` holds all these permissions.

## Resource list

The list is sorted by group, resources without group last. Filter it with **Filter by group**, search by name, group or schedule, or select a column header to sort by that column.

## Delete a resource

Select the delete icon in the list and confirm. The dialog names the number of bookings with this resource: bookings with only this resource are deleted, other bookings lose this resource. Users of upcoming bookings receive a cancellation or change email. The resource is removed from [blocked times](blocked-times.md); a blocked time without resources is deleted. Options remain. Opening hours, roles, groups and options that a resource uses cannot be deleted; the error names the resources.

## Rules

[resources spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resources/spec.md), [resource management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resource-management-ui/spec.md); prices per hour or per day: [resources](https://github.com/josxha/slotter/blob/main/openspec/changes/price-per-hour-or-day/specs/resources/spec.md), [resource management UI](https://github.com/josxha/slotter/blob/main/openspec/changes/price-per-hour-or-day/specs/resource-management-ui/spec.md), [app layout](https://github.com/josxha/slotter/blob/main/openspec/changes/price-per-hour-or-day/specs/app-layout/spec.md).
