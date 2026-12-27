# Proposal

## Why

Some bookings and event fees are paid from a budget, e.g. the money of a cost centre. Slotter cannot record which budget pays, how much is left or who may use it. The feature is called "budgets", not "projects": projects of users and groups with their documentation (issue #103) are a different feature and need not have a budget.

## What Changes

- New: budgets with name, optional description, owner (the user who controls the budget), members (users who may use the budget), amount, period (from, to) and the flag "may be overdrawn".
- New permissions in the new category "Budgets":
  - "Create budgets": create a budget; the creator cannot change it afterwards.
  - "Manage budgets": see all budgets, change and delete them (administrative changes).
  - "Allow budget overdrafts": set "may be overdrawn" on a budget. A budget with this flag has no lower limit; without it, a charge that would make the remaining amount negative is rejected.
- Bookings with a total above 0 and event registrations with a fee above 0 ask for "Payment": "Pay yourself" or a budget the user they are for owns or is a member of, whose period has not ended and contains the booking or event from start to end. Without such a budget the field is hidden and the user pays themselves. Each budget sets whether a charge needs a purpose (e.g. "Print prototype"): required (default), optional or none. Card payment and credit balances can join this choice later.
- Budgets with too little left are listed but cannot be chosen ("no budget left", "only <amount> left").
- A charge is a payment: the booking or registration is "paid via <budget>". Cancelling releases the charge.
- Waiting-list entries reserve the fee on the budget; getting a place turns the reservation into a charge, waiting in vain releases it.
- Events can be assigned to a budget (no purpose): their resource bookings then cost the regular price and are charged to the budget; paid participant fees flow into the budget as income.
- Every creation, change and deletion of a budget is kept in the budget history and recorded in the event log.
- Budget page lists all charged bookings and registrations, filtered by user and time, with the sum.
- Backups get a section "budgets".

Out of scope: personal credit balances of users (issue #61 also mentions them), charging material shop purchases (not merged yet), topping up (managers raise the amount instead), budget dimension in statistics.

## Capabilities

### New Capabilities

- `budgets`: budgets, their budget, permissions, charges of bookings and registrations, history and deletion.
- `budgets-ui`: budget pages, navigation entry and charge list with filters.

### Modified Capabilities

- `bookings`: bookings of events on a budget cost the regular price; a charge to a budget sets the payment status "paid via <budget>".
- `booking-ui`: payment choice and purpose on the booking page and edit form, budgets with too little left, payment filter "paid via a budget".
- `event-registration`: charged registrations are paid via the budget; registering again replaces the charge.
- `event-registration-ui`: payment choice when registering or joining the waiting list; participant list shows the budget.
- `events`: an event may be on a budget.
- `event-management-ui`: budget field in the event form.
- `backups`: new section "budgets" and its dependencies.

## Impact

- New tables for budgets, members and budget history; booking and registration get an optional budget and purpose; payments get an optional budget (migration, no data changes).
- Booking and registration services check the budget in the saving transaction.
- New pages under `/budgets`, navigation entry, resx strings (en, de), event types, user deletion participant, backup section.
- Docs: new feature page `docs/features/budgets.md`, README/docs index, privacy data inventory (purpose, members).
