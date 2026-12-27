# Projects

A project is a budget that its owner and members can charge bookings and event registrations to, e.g. a research project or a cost centre. Each project has an owner, members, a budget and a period. Projects are under **Projects**.

![Project page with budget, charges and history](../images/screenshots/projects.png){ .screenshot }

## Creating and managing

Users with "Create projects" create a project with name, description, owner, members, budget, first and last day. Afterwards they can view it, but not change it. Users with "Manage projects" change and delete projects; every change is recorded in the project's history and the event log. A project with charges cannot be deleted.

"May be overdrawn" lets charges exceed the budget without a limit. Only users with "Allow project overdrafts" can set or change it.

## Paying with a project

When a booking has a price and the user may charge at least one running project, the booking form asks for **Payment**: pay yourself or one of these projects, with its remaining budget. A project without enough budget is listed but cannot be chosen. With a project, the form asks for a **Purpose**, e.g. "Print prototype": each project sets whether it is required, optional or not asked. The booking then counts as paid via the project.

Registrations for events with a fee work the same way. On the waiting list, the fee is reserved on the project; it is charged when the user gets a place and released if the user waits in vain.

Cancelled bookings and registrations release their charge.

## Events on a project

An event can be assigned to a project. Its resource bookings then cost their regular price and are charged to the project, without a purpose. Paid participant fees of the event flow into the project's budget as income.

## Project page

The project page shows the budget, used and reserved amounts, income and the remaining budget, and lists the charges, filtered by user and time. The owner, the creator and users with "Manage projects" see all charges and the history. Members see the project, its budget and only their own charges.

## Rules

[Projects spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-project-budgets/specs/projects/spec.md), [project pages spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-project-budgets/specs/projects-ui/spec.md).
