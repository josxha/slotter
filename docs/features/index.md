# Features

Slotter describes what can be booked, when, and by whom, with a few building blocks. The example below is a makerspace; the same blocks fit rooms, equipment loans or lab machines.

## Building blocks

| Block | What it defines | Example |
|---|---|---|
| [Opening hours](opening-hours.md) | Named schedules with weekly time windows, exceptions and validity periods. A schedule can be limited by a parent schedule. | "Building" Mon–Fri 08:00–20:00; "Workshop hours" Mon–Fri 09:00–18:00 inside it, closed on public holidays. |
| [Resources](resources.md) | What is booked: price per hour, parallel instances, slot length, minimum duration, cancellation deadline, opening hours, booking access. | "Laser cutter 60 W", €6.00 per hour, 30-minute slots, bookable in "Workshop hours". "Workbench" with 4 instances. |
| [Resource groups](resource-groups.md) | Order and filter resources. Users can book any free resource of a group. | "3D printing" with two identical printers: book "any" and get the free one. |
| [Options](resource-options.md) | Choices made when booking, with prices that add to or replace the resource price. | "Material": PLA +€0.50 per hour, own material −€0.50 per hour. |
| [Roles](roles.md) | Permissions for management pages and booking rights; also restrict access to resources, option values and extra opening hours. | "Member" may book; "Staff" manages resources and books for others in the evening. |
| [Bookings](bookings.md) | One or more resources for one period, with price, booking fields, confirmation and reminder emails. | Jane books "Prusa MK4 #1" on Wednesday 14:00–17:00 with PLA. |
| [Blocked times](blocked-times.md) | Periods in which resources or some of their instances cannot be booked, with a public reason. | "Table saw" blocked for maintenance on Wednesday morning. |

Accounts, sign-in methods and the first administrator: [Accounts and sign-in](sign-in.md). Managing accounts: [Users](users.md). Who changed what: [Event log](event-log.md).

## Navigation and permissions

Management pages are grouped under **Administration** in the navigation. Each entry is shown only if one of your roles grants its permission:

| Page | Permission |
|---|---|
| [Opening hours](opening-hours.md) | Manage opening hours |
| [Resources](resources.md) | Manage resources |
| [Resource groups](resource-groups.md) | Manage resources |
| [Options](resource-options.md) | Manage resources |
| [Blocked times](blocked-times.md) | Manage blocked times |
| [Roles](roles.md) | Manage roles |
| [Event log](event-log.md) | View event log |

Members of `Administrator` hold every permission. Permission changes take effect without signing in again.

## Top bar

- **Language** (left of the account menu): switch between English and German. Dates and times follow the selected language; times use 24-hour format.
- **Account menu** (your user name; an icon on small screens): **Profile** and **Log out**. Visitors who are not signed in find **Log in** and **Register** there.
- The browser tab shows the page name and the instance name, e.g. "Resources | Slotter" ([configuration](../get-started/configuration.md)).

## Forms

Saving a form returns to its list and shows a confirmation. Errors keep the form open. A new role opens its page so you can add members.
