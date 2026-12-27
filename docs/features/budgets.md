# Budgets

A budget is an amount that its owner and members can charge bookings, event registrations and events to, e.g. the money of a cost centre. Each budget has an owner, members, an amount and a period. Budgets are under **Budgets**.

![Budget page with amount, charges and history](../images/screenshots/budgets.png){ .screenshot }

## Creating and managing

Users with "Create budgets" create a budget with name, description, owner, members, amount, first and last day. Afterwards they can view it, but not change it. Users with "Manage budgets" change and delete budgets; every change is recorded in the budget's history and the event log. A budget with charges cannot be deleted.

"May be overdrawn" lets charges exceed the amount without a limit. Only users with "Allow budget overdrafts" can set or change it.

## Paying with a budget

When a booking has a price and the user may charge at least one running budget, the booking form asks for **Payment**: pay yourself or one of these budgets, with its remaining amount. A budget with too little left is listed but cannot be chosen. With a budget, the form asks for a **Purpose**, e.g. "Print prototype": each budget sets whether it is required, optional or not asked. The booking then counts as paid via the budget.

Registrations for events with a fee work the same way. On the waiting list, the fee is reserved on the budget; it is charged when the user gets a place and released if the user waits in vain.

Cancelled bookings and registrations release their charge.

## Events on a budget

An event can be assigned to a budget. Its resource bookings then cost their regular price and are charged to the budget, without a purpose. Paid participant fees of the event flow into the budget as income.

## Budget page

The budget page shows the amount, the used and reserved amounts, income and the remaining amount, and lists the charges, filtered by user and time. The owner, the creator and users with "Manage budgets" see all charges and the history. Members see the budget, its amount and only their own charges.

## Rules

[Budgets spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-project-budgets/specs/budgets/spec.md), [budget pages spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-project-budgets/specs/budgets-ui/spec.md).
