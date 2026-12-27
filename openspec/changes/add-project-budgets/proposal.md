# Proposal

## Why

Some bookings and event fees are paid from a project budget, e.g. a funded project with a cost centre. Slotter cannot record which project pays, how much budget is left or who may use it.

## What Changes

- New: projects with name, optional description, owner (the user who controls the budget), members (users who may use the budget), budget, period (from, to) and the flag "may be overdrawn".
- New permissions in the new category "Projects":
  - "Create projects": create a project; the creator cannot change it afterwards.
  - "Manage projects": see all projects, change and delete them (administrative changes).
  - "Allow project overdrafts": set "may be overdrawn" on a project. A project with this flag has no lower limit; without it, a charge that would make the remaining budget negative is rejected.
- Bookings with a total above 0 and event registrations with a fee above 0 ask for "Payment": "Pay yourself" or a project the user they are for owns or is a member of, whose period has not ended and contains the booking or event from start to end. Without such a project the field is hidden and the user pays themselves. Each project sets whether a charge needs a purpose (e.g. "Print prototype"): required (default), optional or none. Card payment and credit balances can join this choice later.
- Projects without enough budget are listed but cannot be chosen ("no budget left", "only <amount> left").
- A charge is a payment: the booking or registration is "paid via <project>". Cancelling releases the charge.
- Waiting-list entries reserve the fee on the project; getting a place turns the reservation into a charge, waiting in vain releases it.
- Events can be assigned to a project (no purpose): their resource bookings then cost the regular price and are charged to the project; paid participant fees flow into the project budget as income.
- Every creation, change and deletion of a project is kept in the project history and recorded in the event log.
- Project page lists all charged bookings and registrations, filtered by user and time, with the sum.
- Backups get a section "projects".

Out of scope: personal credit balances of users (issue #61 also mentions them), charging material shop purchases (not merged yet), topping up (managers raise the budget instead), project dimension in statistics.

## Capabilities

### New Capabilities

- `projects`: projects, their budget, permissions, charges of bookings and registrations, history and deletion.
- `projects-ui`: project pages, navigation entry and charge list with filters.

### Modified Capabilities

- `bookings`: bookings of events on a project cost the regular price; a charge to a project sets the payment status "paid via <project>".
- `booking-ui`: payment choice and purpose on the booking page and edit form, projects without enough budget, payment filter "paid via a project".
- `event-registration`: charged registrations are paid via the project; registering again replaces the charge.
- `event-registration-ui`: payment choice when registering or joining the waiting list; participant list shows the project.
- `events`: an event may be on a project.
- `event-management-ui`: project field in the event form.
- `backups`: new section "projects" and its dependencies.

## Impact

- New tables for projects, members and project history; booking and registration get an optional project and purpose; payments get an optional project (migration, no data changes).
- Booking and registration services check the budget in the saving transaction.
- New pages under `/projects`, navigation entry, resx strings (en, de), event types, user deletion participant, backup section.
- Docs: new feature page `docs/features/projects.md`, README/docs index, privacy data inventory (purpose, members).
