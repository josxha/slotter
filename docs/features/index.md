# Features

Slotter describes what can be booked, when, and by whom, with a few building blocks. The example below is a makerspace; the same blocks fit rooms, equipment loans or lab machines.

## Building blocks

| Block | Purpose | Example |
|---|---|---|
| [Opening hours](opening-hours.md) | When something is open. | "Workshop hours" Mon–Fri 09:00–18:00 inside "Building", closed on public holidays. |
| [Resources](resources.md) | What is booked, at which price per hour or per day, in which opening hours and by whom. | "Laser cutter 60 W", €6.00 per hour, bookable in "Workshop hours". |
| [Resource groups](resource-groups.md) | Order resources and let users book any free resource of a group. | "3D printing" with two identical printers. |
| [Options](resource-options.md) | Choices made when booking that change the price. | "Material": PLA +€0.50 per hour, own material −€0.50 per hour. |
| [Roles](roles.md) | Permissions, plus access to resources, option values and [opening hours per role](resources.md#create-or-edit-a-resource). | "Member" may book; "Staff" manages resources and may also book in the evening. |
| [Bookings](bookings.md) | Resources reserved for a user and a period. | Jane books "Prusa MK4 #1" on Tuesday 14:00–17:00. |
| [Booking fields and feedback](booking-fields.md) | Questions per resource or group, asked when booking or as feedback after it; staff complete the booking. | "Camera" asks for the cost centre when booking; on return staff tick the parts returned. |
| [Booking calendar](booking-calendar.md) | One day of all resources, with free times to book. | Jane sees that one of two printers is free from 13:00 and drags 13:00–15:00. |
| [Blocked times](blocked-times.md) | Periods in which resources cannot be booked. | "Table saw" blocked for maintenance on Wednesday morning. |
| [Announcements](announcements.md) | Short notes on the home page for everyone, signed-in users or some roles. | "Resin sold out" for role "Member" until Friday. |
| [Events](events.md) | Introductions and workshops that use some resources and block others; users register for them. | "Laser cutter introduction" Monday 09:45–11:15 uses the laser cutter, blocks 2 of 4 printers and has 5 places; participants get the role "Laser cutter" on completion. |

Starting point with your next bookings and events: [Home page](home.md). Accounts, sign-in methods and the first administrator: [Accounts and sign-in](sign-in.md). Managing accounts: [Users](users.md). Who changed what: [Event log](event-log.md). Removing old personal data: [Data cleanup](data-cleanup.md). Saving and restoring data: [Backups](backups.md).

## General

### Navigation and permissions

The navigation has no submenus. Entries for daily work come first; management pages follow under the headings **Resources**, **Users and roles** and **System**. Each entry is shown only if one of your roles grants its permission, and a heading only if it has an entry for you:

| Heading | Page | Permission |
|---|---|---|
| – | [Events](events.md) | None to register; "Manage events" to manage |
| – | [Blocked times](blocked-times.md) | Manage blocked times |
| Resources | [Resources](resources.md), [Resource groups](resource-groups.md), [Options](resource-options.md) | Manage resources |
| Resources | [Opening hours](opening-hours.md) | Manage opening hours |
| Users and roles | [Users](users.md) | Manage users |
| Users and roles | [Roles](roles.md) | Manage roles |
| System | [Announcements](announcements.md) | Manage announcements |
| System | [Event log](event-log.md) | View event log |
| System | [Data cleanup](data-cleanup.md) | Clean up data |
| System | [Backups](backups.md) | Manage backups or Restore backups |

Members of `Administrator` hold every permission. Permission changes take effect without signing in again. After sign-in you return to the page you asked for, or to the home page if you may not open it.

### Top bar

- **Language** (left of the account menu): switch between English and German. Dates and times follow the selected language, e.g. 2:00 PM in English and 14:00 in German. Opening hours always use the 24-hour format.
- **Account menu** (your user name; an icon on small screens): **Profile** and **Log out**. Visitors who are not signed in find **Log in** and **Register** there.
- The browser tab shows the page name and the instance name, e.g. "Resources | Slotter" ([configuration](../get-started/configuration.md)).

### Forms

Saving a form returns to its list and shows a confirmation. Errors keep the form open. A new role opens its page so you can add members.
