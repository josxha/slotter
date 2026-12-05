---
hide:
  - navigation
  - toc
---

# Slotter { style="display: none" }

<div align="center" markdown>

![Slotter](images/logo_with_name.png){ width="280" }

**Open source booking system for shared resources such as machines, rooms and equipment.**

[Get started](get-started/index.md){ .md-button .md-button--primary }
[Features](features/index.md){ .md-button }

</div>

![Booking a 3D printer: resource, duration, day and free start times](images/screenshots/book.png){ .screenshot }

## What Slotter does

<div class="grid cards" markdown>

-   **Book in a few steps**

    ---

    Choose resources or any free resource of a group, the duration and a day. Slotter lists only start times that fit opening hours, bookings and blocked times.

    [Bookings](features/bookings.md)

-   **Opening hours that nest**

    ---

    Weekly time windows, holidays and other exceptions, validity periods, and parent schedules such as a lab inside a building.

    [Opening hours](features/opening-hours.md)

-   **Resources, groups and options**

    ---

    Prices per hour, parallel instances, slot length, cancellation deadline, options such as materials with surcharges or discounts.

    [Resources](features/resources.md)

-   **Roles and permissions**

    ---

    Grant management rights by role. Restrict who may book a resource or an option value.

    [Roles](features/roles.md)

-   **Sign-in your way**

    ---

    Local accounts, LDAP or an OpenID Connect provider. The first account becomes administrator.

    [Accounts and sign-in](features/sign-in.md)

-   **One container, one file**

    ---

    A single Docker image with SQLite. Migrations run at startup. English and German UI.

    [Get started](get-started/index.md)

</div>

## Screenshots

<div class="grid screenshots" markdown>

![Resource list with groups, prices and opening hours](images/screenshots/resources.png){ .screenshot }

![Opening hours with weekly time windows](images/screenshots/opening-hours.png){ .screenshot }

![Option with values that add to or replace the resource price](images/screenshots/options.png){ .screenshot }

![All bookings with filters](images/screenshots/all-bookings.png){ .screenshot }

</div>

## Where behavior is specified

Slotter is built spec-driven with [OpenSpec](https://github.com/Fission-AI/OpenSpec). The specifications in [`openspec/specs/`](https://github.com/josxha/slotter/tree/main/openspec/specs) define the exact behavior. These pages explain how to use and run Slotter and link to the specifications instead of repeating them. How to contribute: [Development](development/index.md).
