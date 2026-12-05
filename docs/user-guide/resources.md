# Resources

Resources are what users book: machines, rooms, introductions. Path: **Administration → Resources** (`/resources`). Requires the permission "Manage resources".

## Create or edit a resource

1. Open **Resources** and select **New resource** or an existing resource.
2. Enter the data:

    | Field | Meaning |
    |---|---|
    | Name | Unique, at most 100 characters. |
    | Price per hour | 0 or more, 2 decimals, in the instance currency (see [Configuration](../operations/configuration.md)). |
    | Instances | Parallel bookings, 1–100. |
    | Slot length | Minutes; bookings start and end on this grid. 5–240, must divide 24 hours. |
    | Minimum duration | Multiple of the slot length. Empty = one slot. |

3. Select the default opening hours and the booking end rule:
    - **Within opening hours**: the whole booking lies in the opening hours.
    - **End may exceed opening hours**: only the start must lie in the opening hours (e.g. a print job).
    - **End in a later opening**: start and end lie in opening hours, closed time in between is allowed (e.g. loans).
4. Optional: add **opening hours per role**. Holders of the role may also book in these hours. A booking must fit one applicable schedule; schedules are not combined.
5. Set **booking access** and **self-booking** (see below).
6. Optional: add **materials** with price per hour and whether the price adds to or replaces the resource price. "Material required" forces a choice when booking.
7. Save. Errors are shown at the fields; nothing is saved while errors exist.

## Who may book

- **Booking access**: all signed-in users, or holders of selected roles. A booking can only be made for a user with access.
- **Self-booking**: everyone with access, or holders of selected roles. No role selected means nobody books themselves; staff book for them. The form warns about self-booking roles without booking access.
- **Book for others**: permission on the [role pages](roles.md). Holders may book any resource for a user with access.
- `Administrator` has access, self-booking and "book for others" on every resource.

## Delete a resource

Select the delete icon in the list and confirm. Opening hours and roles that a resource uses cannot be deleted; the error names the resources.

## Rules

[resources spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resources/spec.md), [resource management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resource-management-ui/spec.md).
