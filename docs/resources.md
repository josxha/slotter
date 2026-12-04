# Resources

Resources are the things users book: machines, rooms, introductions. Manage them under **Administration → Resources** (`/resources`). The page needs the permission "Manage resources".

## Fields

| Field | Meaning |
|---|---|
| Name | Unique, at most 100 characters. |
| Price per hour | 0 or more, 2 decimals, in the instance currency. |
| Instances | Parallel bookings, 1–100. |
| Slot length | Minutes; bookings start and end on this grid. 5–240, must divide 24 hours. |
| Minimum duration | Multiple of the slot length. Empty = one slot. |
| Default opening hours | Schedule that applies to everyone. |
| Booking end | Within opening hours; end may exceed opening hours; end in a later opening (closed time in between allowed). |
| Opening hours per role | Extra schedule for holders of a role. A booking must fit one applicable schedule. |
| Materials | Name, price per hour, and whether the price adds to or replaces the resource price. "Material required" forces a choice. |

## Who may book

- **Booking access**: all signed-in users, or holders of selected roles. A booking can only be made for a user with access.
- **Self-booking**: everyone with access, or holders of selected roles. No role selected means nobody books themselves; staff book for them. The form warns about self-booking roles that lack booking access.
- **Book for others**: permission on the role pages. Holders may book any resource for a user with access.
- `Administrator` has access, self-booking and "book for others" on every resource.

Roles and opening hours that a resource uses cannot be deleted; the error names the resources.

## Currency

Setting `App:Currency` (ISO 4217 code, default `EUR`), e.g. environment variable `App__Currency=CHF`. Prices are shown with the currency symbol and the number format of the UI language. Changing the setting does not convert stored prices. An unknown code stops the start.
