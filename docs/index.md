---
hide:
  - navigation
  - toc
---

# Slotter { style="display: none" }

<div align="center" markdown>

![Slotter](images/logo_with_name.png){ width="280" }

**Open source booking system for shared resources such as machines, rooms and equipment.**

[Features](features/index.md){ .md-button .md-button--primary }
[Self-hosting](get-started/index.md){ .md-button }
[Contributing](development/index.md){ .md-button }

</div>

![Booking a 3D printer: resource, duration, day and free start times](images/screenshots/book.png){ .screenshot }

## What Slotter does

<div class="grid cards" markdown>

-   **Bookings**

    ---

    Book a resource, or any free resource of a group, for a free start time.

    [Bookings](features/bookings.md)

-   **Booking fields and feedback**

    ---

    Ask questions when booking and collect feedback after use.

    [Booking fields and feedback](features/booking-fields.md)

-   **Booking calendar**

    ---

    See a day or week of all resources and drag over free times to book.

    [Booking calendar](features/booking-calendar.md)

-   **Opening hours**

    ---

    Define when resources can be booked, with exceptions and parent schedules.

    [Opening hours](features/opening-hours.md)

-   **Resources**

    ---

    Describe what can be booked, priced per hour or per day, with settings shared in groups and options such as materials.

    [Resources](features/resources.md)

-   **Roles**

    ---

    Grant permissions and restrict access to resources by role. View Slotter as roles or users to check them.

    [Roles](features/roles.md)

-   **Events**

    ---

    Plan introductions and workshops that book some resources and block others, and let users register or join a waiting list.

    [Events](features/events.md)

-   **Home page**

    ---

    See your bookings and events of the next 4 weeks and start booking from the home page.

    [Home page](features/home.md)

-   **Calendar subscription**

    ---

    Follow your bookings and events in a calendar app through a personal subscription link.

    [Calendar subscription](features/calendar-subscription.md)

-   **Announcements**

    ---

    Show short notes on the home page to everyone, signed-in users or selected roles.

    [Announcements](features/announcements.md)

-   **Wiki**

    ---

    Keep instructions and rules as pages; each resource has an overview page with its rules and pages.

    [Wiki](features/wiki.md)

-   **Projects**

    ---

    Users document what they built with a bill of materials; others rebuild it and base their page on it.

    [Projects](features/projects.md)

-   **Translations**

    ---

    Enter names and descriptions in every UI language; users see their language.

    [Translations](features/translations.md)

-   **Email templates**

    ---

    Adapt subject and text of every email per language, with placeholders and a preview.

    [Email templates](features/email-templates.md)

-   **Sign in**

    ---

    Use local accounts, LDAP or an OpenID Connect provider, with an optional legal notice, privacy policy and terms of use.

    [Accounts and sign-in](features/sign-in.md)

-   **Lending**

    ---

    Lend resources and further devices, hand them over with a checklist, extend paid loans and charge a late fee.

    [Lending](features/lending.md)

-   **Budgets**

    ---

    Charge bookings, event registrations and events to budgets with owner, members, period and purpose.

    [Budgets](features/budgets.md)

-   **Wallets**

    ---

    A balance per user that pays bookings and registrations and receives refunds, credited by staff.

    [Wallets](features/wallets.md)

-   **Statistics**

    ---

    See bookings, booked hours and revenue per resource, filter by options or user attributes and export them as CSV.

    [Statistics](features/statistics.md)

-   **Data cleanup**

    ---

    Delete or anonymize old personal data and keep usage data for statistics.

    [Data cleanup](features/data-cleanup.md)

-   **Backups**

    ---

    Back up all or some data on a schedule and restore parts of it with a preview.

    [Backups](features/backups.md)

-   **Deployment**

    ---

    Run one Docker image with a PostgreSQL database.

    [Self-hosting](get-started/index.md)

</div>

## Screenshots

<div class="grid screenshots" markdown>

![Resource list with groups, prices and opening hours](images/screenshots/resources.png){ .screenshot }

![Opening hours with weekly time windows](images/screenshots/opening-hours.png){ .screenshot }

![Option with values that add to or replace the resource price](images/screenshots/options.png){ .screenshot }

![All bookings with filters](images/screenshots/all-bookings.png){ .screenshot }

</div>

## Where to go next

- **Find out what Slotter does**: [Features](features/index.md), with screenshots of each page.
- **Run it for your organization**: [Self-hosting](get-started/index.md) covers trying it locally, installation, configuration, updates and backups.
- **Improve it**: [Contributing](development/index.md) explains how to report issues, propose changes and try them out. You do not need to be a developer.

Slotter is built spec-driven with [OpenSpec](https://github.com/Fission-AI/OpenSpec): the specifications in [`openspec/specs/`](https://github.com/josxha/slotter/tree/main/openspec/specs) define the exact behavior. These pages explain how to use and run Slotter and link to the specifications for the details.
