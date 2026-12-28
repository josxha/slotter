# Features

Slotter describes what can be booked, when, and by whom, with a few concepts. The examples below come from a makerspace; the same concepts fit rooms, equipment loans or lab machines.

## Concepts

| Concept | Purpose | Example |
|---|---|---|
| [Opening hours](opening-hours.md) | When something is open. | "Workshop hours" Mon–Fri 09:00–18:00 inside "Building", closed on public holidays. |
| [Resources](resources.md) | What is booked, at which price, in which opening hours and by whom. | "Laser cutter 60 W", €6.00 per hour, bookable in "Workshop hours". |
| [Resource groups](resource-groups.md) | Set booking settings once for their resources and let users book any free resource of a group. | "3D printing" with two identical printers. |
| [Options](resource-options.md) | Choices made when booking that change the price or the booking rules. | "Material": PLA +€0.50 per hour, own material −€0.50 per hour. |
| [Roles](roles.md) | Permissions, plus access to resources, option values and extra opening hours; view Slotter as roles or users to check them. | "Member" may book; "Staff" manages resources and may also book in the evening. |
| [Bookings](bookings.md) | A resource reserved for a user and a period. | Jane books "Prusa MK4" on Tuesday 14:00–17:00. |
| [Booking fields and feedback](booking-fields.md) | Questions asked when booking or as feedback afterwards; staff complete the booking. | "Camera" asks for the purpose; on return staff tick the parts that came back. |
| [Booking calendar](booking-calendar.md) | A day or week of all resources, with free times to book. | Jane sees that one of two printers is free from 13:00 and drags 13:00–15:00. |
| [Blocks](blocks.md) | Periods in which resources cannot be booked. | "Table saw" blocked for maintenance on Wednesday morning. |
| [Events](events.md) | Introductions and workshops that use some resources and block others; users register for them or join a waiting list. | "Laser cutter introduction" with 5 places; participants get the role "Laser cutter" on completion. |
| [Announcements](announcements.md) | Short notes on the home page. | "Resin sold out" for members until Friday. |
| [Wiki](wiki.md) | Instructions and rules as pages, with an overview page per resource. | "Laser cutter safety" for members, below the overview page of "Laser cutter 60 W". |
| [Projects](projects.md) | Users document what they built; others rebuild it. | "Laser-cut box" with its bill of materials and a rebuild "Laser-cut box v2". |
| [Quizzes](quizzes.md) | Questions drawn from pools, with a pass mark; events can require a pass. | "Laser safety" draws 5 questions from "Laser basics"; the laser cutter introduction requires it. |

More pages:

- [Home page](home.md): your next bookings and events.
- [Calendar subscription](calendar-subscription.md): your bookings and events in a calendar app.
- [Accounts and sign-in](sign-in.md): local accounts, LDAP and organization accounts, legal notice, privacy policy and terms of use.
- [Users](users.md): manage accounts.
- [Email templates](email-templates.md): adapt the emails Slotter sends.
- [Translations](translations.md): names and descriptions in every UI language.
- [Budgets](budgets.md): budgets that bookings and registrations are charged to.
- [Wallets](wallets.md): balances that pay bookings and registrations and receive refunds.
- [Statistics](statistics.md): usage of resources, with filters and CSV export.
- [Event log](event-log.md): who changed what.
- [Data cleanup](data-cleanup.md): remove old personal data.
- [Backups](backups.md): save and restore data.

## Who sees what

Users get permissions through their [roles](roles.md). The navigation shows only the pages a user may open. Pages for daily work come first; management pages follow under **Resources**, **Budgets**, **Wallets**, **Quizzes**, **Users and roles** and **System**.

| Page | Permission |
|---|---|
| Book, Calendar, Bookings | Every signed-in user sees the calendar and their bookings; booking needs "Book resources" or "Book for others" |
| [Events](events.md) | None to register; "Manage events" to create and manage; "Manage event templates" for templates |
| [Blocks](blocks.md) | Manage blocks |
| [Resources](resources.md), [Resource groups](resource-groups.md), [Options](resource-options.md) | Manage resources |
| [Budgets](budgets.md) | Owners and members see their budgets; "Create budgets", "Manage budgets", "Allow budget overdrafts" |
| [Wallets](wallets.md) | Every signed-in user sees their own wallet; "Manage wallets" for all wallets, credits and debits |
| [Statistics](statistics.md) | View statistics |
| [Opening hours](opening-hours.md) | Manage opening hours |
| [Users](users.md) | Manage users |
| [Roles](roles.md) | Manage roles |
| [Announcements](announcements.md) | Manage announcements |
| [Wiki](wiki.md) | None to read pages for everyone, signed-in users or your roles; "Manage wiki" to write |
| [Projects](projects.md) | None to read; "Create projects" to create and rebuild; members change their projects; "Moderate projects" for all projects |
| [Quizzes](quizzes.md) | None to take a quiz; "Manage quizzes" for pools and quizzes; "View quiz results" for the attempts of all users |
| [Email templates](email-templates.md) | Manage email templates |
| [Event log](event-log.md) | View event log |
| [Data cleanup](data-cleanup.md) | Clean up data |
| [Backups](backups.md) | Manage backups or Restore backups |

Members of the built-in role "Administrator" hold every permission. Permission changes apply without signing in again.

## Language

Slotter is available in English and German. Switch the language in the top bar; dates and times follow it, e.g. 2:00 PM in English and 14:00 in German.

Signed-in users keep their language in their account: it applies in every browser and to the emails Slotter sends them. The first sign-in stores the language in use; choosing another language in the top bar changes it. See the [account language spec](https://github.com/josxha/slotter/blob/main/openspec/specs/account-language/spec.md) for the rules.
