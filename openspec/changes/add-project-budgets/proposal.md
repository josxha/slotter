# Proposal

## Why

Some bookings and event fees are paid from a project budget, e.g. a funded project with a cost centre. Slotter cannot record which project pays, how much budget is left or who may use it.

## What Changes

- New: projects with name, optional description, owner (the user who controls the budget), members (users who may use the budget), budget, period (from, to) and the flag "may be overdrawn".
- New permissions in the new category "Projects":
  - "Create projects": create a project; the creator cannot change it afterwards.
  - "Manage projects": see all projects, change and delete them (administrative changes).
  - "Allow project overdrafts": set "may be overdrawn" on a project. A project with this flag has no lower limit; without it, a charge that would make the remaining budget negative is rejected.
- Bookings with a total above 0 and event registrations with a fee above 0 can be charged to a project the user they are for owns or is a member of, if the booking or event starts within the project's period. Each charge needs a purpose (e.g. "Print prototype").
- Charged bookings and registrations have no "paid / not paid" status; they show the project instead. Cancelling releases the charge.
- Every creation, change and deletion of a project is kept in the project history and recorded in the event log.
- Project page lists all charged bookings and registrations, filtered by user and time, with the sum.
- Backups get a section "projects".

Interpretation to confirm: "Allow project overdrafts" only decides who may set "may be overdrawn" on a project; it does not let its holders overdraw every project. Alternative: the permission also lets its holders overdraw any project.

Out of scope: personal credit balances of users (issue #61 also mentions them), charging material shop purchases (not merged yet), topping up (managers raise the budget instead), project dimension in statistics.

## Capabilities

### New Capabilities

- `projects`: projects, their budget, permissions, charges of bookings and registrations, history and deletion.
- `projects-ui`: project pages, navigation entry and charge list with filters.

### Modified Capabilities

- `bookings`: payment status applies only to bookings not charged to a project.
- `booking-ui`: project and purpose on the booking page, details page and edit form; payment filter "charged to a project".
- `event-registration`: payment mark only for registrations not charged to a project; registering again replaces the charge.
- `event-registration-ui`: project and purpose when registering; participant list shows the project.
- `backups`: new section "projects" and its dependencies.

## Impact

- New tables for projects, members and project history; booking and registration get an optional project and purpose (migration, no data changes).
- Booking and registration services check the budget in the saving transaction.
- New pages under `/projects`, navigation entry, resx strings (en, de), event types, user deletion participant, backup section.
- Docs: new feature page `docs/features/projects.md`, README/docs index, privacy data inventory (purpose, members).
