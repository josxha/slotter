<p align="center"><img src="docs/images/logo_with_name.png" alt="Slotter" width="200"></p>

# Slotter

[![codecov](https://codecov.io/gh/josxha/slotter/graph/badge.svg)](https://codecov.io/gh/josxha/slotter)

Open source booking system for shared resources such as machines and rooms.

Status: early development. Opening hours, roles and permissions, resources with groups and options, bookings, booking calendar, blocks, events, event log and email are implemented.

Documentation: https://josxha.github.io/slotter/

![Booking a 3D printer](docs/images/screenshots/book.png)

## Features

- Opening hours: weekly time windows, validity periods, exceptions such as holidays, parent schedules that limit child schedules.
- Roles with fine-grained permissions; the first account becomes administrator. View Slotter as roles or as another user to check what they see.
- User management: create accounts with a password or an email invitation, deactivate and delete accounts. Users can only pass on permissions they hold.
- Configurable user attributes (e.g. student number), editable by users or only by user managers, optionally from LDAP.
- Resources with prices per hour or per day, opening hours per role and booking access by role; resource groups that set these once for their resources, which can override them; sets of resources booked as one, e.g. several printers of one model; reusable options such as materials.
- Bookings of one resource in steps (a resource or any resource of a group, duration, day, free start times), price, configurable booking fields (e.g. terms of use), confirmation and reminder emails, cancellation deadline per group or resource, changes by staff, list of all bookings and change history per booking.
- Lending: lendable resources with hand-over fields, further devices as free text, extension paid when extending, early return, optional late fee and an overdue email; loans of devices that are not resources.
- Booking fields defined once and assigned to resources or groups, asked when booking or as feedback after the booking (e.g. a checklist of returned parts); staff complete bookings.
- Booking calendar: one day of all resources with bookings, blocks and free capacity; click or drag over free times to book. Other users' bookings show no personal data unless the viewer may view bookings.
- Blocks: block resources, single members of a set or a number of them for a period or until further notice with a public reason; affected bookings are kept or cancelled per booking.
- Events such as introductions and workshops: minute-exact periods, places and fee, a responsible user for whom used resources are booked, blocked resources, copy, templates for recurring events, and cancel with reason. Users register themselves, optionally restricted to roles and with questions, or join a waiting list when the event is full; events below their minimum of participants are cancelled automatically at a deadline; organizers mark payments and completion, which can grant a role.
- Home page with your bookings and events of the next 4 weeks and quick actions; visitors see upcoming open events.
- Calendar subscription: a personal link that shows your bookings and events in a calendar app and follows their changes.
- Announcements on the home page for everyone, signed-in users or selected roles, with visibility period and pinning.
- Wiki: instructions and rules as pages with a tree, search, versions and access per page, an overview page per resource with its rules and pages, with Markdown export and print.
- Projects: users document what they built with description and bill of materials; others rebuild a project and base their page on it.
- Translations: names and descriptions of resources, options, events and announcements in every UI language, entered next to the content language.
- Email templates: adapt subject, text and button label of every email per language, with placeholders and a preview.
- Budgets: amounts with owner, members and period that bookings, event registrations and events are charged to, with a purpose per budget, optional overdraft and a page of all charges.
- Wallets: a balance per user that pays bookings and registrations, fully or partly, receives refunds of cancellations and is credited or debited by staff; manual payments with payment details.
- Usage statistics: bookings, booked hours and revenue per resource and group, over time and by options, booking fields or user attributes, with filters and CSV export.
- Event log in the browser: sign-ins, changes and errors, filterable, with configurable retention.
- Data cleanup: delete or anonymize old accounts, bookings, events, blocks and event log entries before a date; deleted accounts leave anonymized usage data.
- Backups: one-time and scheduled backups of selected sections, encrypted download, and restore of all or some sections with a preview of conflicts.
- Sign-in with local accounts, LDAP or an OpenID Connect provider; optional legal notice, privacy policy and terms of use.
- Email over SMTP for account confirmation and password reset.
- English and German UI.

## Compared to Booked Scheduler

Slotter is a new implementation for setups that use [Booked Scheduler](https://www.bookedscheduler.com/) or its fork [LibreBooking](https://github.com/LibreBooking/app).

| | Booked Scheduler / LibreBooking | Slotter |
|---|---|---|
| Stack | PHP, MySQL | .NET 11 Blazor, PostgreSQL |
| Deployment | Web server with PHP and a database | One Docker image, migrations run at startup |
| Access control | Groups and fixed admin types (application, group, resource, schedule admin) | Roles with a permission catalog |
| Event log | Text files on the server | Filterable event log in the UI |
| Specification | – | Behavior specified with [OpenSpec](https://github.com/Fission-AI/OpenSpec) in `openspec/` |
| Maturity | Feature-complete booking system | Early development |

## Quick start

Requires Docker.

```sh
git clone https://github.com/josxha/slotter.git
cd slotter
docker compose up
```

Slotter runs at http://localhost:8080; sent email is visible in Mailpit at http://localhost:8025.

Self-hosting, updates and configuration: [Self-hosting](https://josxha.github.io/slotter/get-started/). Feature overview: [Features](https://josxha.github.io/slotter/features/).

## Contributing

Start with the [contributing guide](https://josxha.github.io/slotter/development/); details for agents and developers are in [CONTRIBUTING.md](CONTRIBUTING.md). This project follows the [Code of Conduct](CODE_OF_CONDUCT.md). Report vulnerabilities as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE)
