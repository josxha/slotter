# Design

## Context

Bookings store their total; event registrations store their fee at registration time. Payment marks live in `Payments` (one row per status change, booking or registration). Writing transactions are serialized by `WriteLock`, so a check and the save in one transaction see a consistent sum. History uses `FieldHistory` (old/new value per field), business events go through `IEventRecorder`.

## Goals / Non-Goals

**Goals:**
- One budget check used by booking creation, booking change, registration and waiting-list joining.
- Charges derived from bookings and registrations, so cancelling releases a charge without extra bookkeeping.

**Non-Goals:**
- No ledger of manual top-ups or corrections; managers change the budget.
- No currency per project; the configured currency applies.

## Decisions

### Charge: chosen project on the booking, payment row for "paid"
`Booking` and `EventRegistration` get `ProjectId` (nullable FK, restrict on delete) and `ProjectPurpose` (max 200): the chosen payment source. `Project.PurposeMode` (`Required`, `Optional`, `None`) decides whether the purpose is checked, may be empty or is dropped; `PaymentProject` carries it to the payment choice. A charge also writes a `Payment` row with status `Paid` and the new nullable `ProjectId`; the payment status logic (newest row) then shows "paid via <project>" without special cases. Removing a charge writes a `NotPaid` row. The amount is the booking total or the registration fee, already stored.
- Alternative: a `ProjectCharges` table with its own amount. Rejected: the amount would duplicate the total and need updating on every booking change.
- Alternative: project only on the payment row. Rejected: waiting-list reservations have no payment yet and still need the project.
- Restrict on delete enforces "delete only without charges" in the database too.

### Used budget computed on read
Used budget = sum of totals of non-cancelled charged bookings plus fees of registered registrations with a project. Reserved = fees of waiting entries with a project. Computed by `ProjectCharges.BalancesAsync` for one or many projects with one query per table, grouped in memory; income = paid fees of registered participants of events on the project. No cached balance column.
- Alternative: balance column updated on each charge. Rejected: every cancel, change, removal and account deletion path would have to update it.

### Budget check inside the saving transaction
`ProjectBudget.Check(project, balance, userId, span, today, amount)` (domain, no EF) returns "not available" or "budget exceeded"; `ProjectBudget.CheckKept` is used when a changed booking, or an event with the same responsible user, keeps its project: only the span within the period and, if the amount grew, the budget count. `ProjectSpan` holds the first day and the day of the last moment (end minus one tick), so a booking ending at midnight after the last day still lies within. `ProjectCharges.ProblemsAsync` maps both to `BookingProblem`s (purpose, amount, project) for the booking, registration and event services; the balance passed in leaves out the item being changed. The booking and registration services load the project and the used sum inside the transaction that saves, after `WriteLock` is taken, so two concurrent charges cannot both pass. Problems are reported like other booking problems (`BookingProblem`), with the project name.

### Permissions and categories
New permissions `CreateProjects`, `ManageProjects`, `AllowProjectOverdrafts` in a new category `Projects`. `ProjectService` checks them; pages use `[Authorize]` for `/projects/new` (Create or Manage, policy `CreateOrManageProjects`) and `/projects/{id}/edit` (`ManageProjects`). `/projects` and `/projects/{id}` need only sign-in; the service decides visibility ("not found").

### Navigation entry for members
The nav entry depends on data (owner, member, creator), not only on a permission. `NavMenu` asks `ProjectService.HasOwnProjectsAsync(userId)` (owner, member or creator; one indexed query per render of the menu, not cached, so a new membership shows without signing in again) in addition to the permission check.

### Project history
`ProjectChanges` table (entity `ProjectChange`) like the event history: kind (created, changed), time, acting user, field changes as JSON (`ProjectHistory`). Owner and members are recorded as user ids, shown with the current name, so deleted accounts leave no name. Deleting a project deletes its history; the event log keeps "project deleted".

### Payment marks and charges
"Mark as paid / not paid" is refused while `ProjectId` is set. The payment choice is a list of sources ("Pay yourself", projects) so card payment and credit balances can be added as further sources later.

### Waiting-list reservations
Waiting entries keep their fee and project from joining; they count as reserved. `EventRegistrationService.PromoteAsync` writes the paid `Payment` row via the project when it promotes an entry, without a budget check. Ended, removed and cancelled entries drop out of the reserved sum by status.

### Deleted accounts
`ProjectDeletionParticipant` removes memberships and nulls `OwnerId`/`CreatedById`. Charges follow their booking or registration (deleted or anonymized by the existing participants).

### Backups
New section `projects` (tables projects, members, history) depending on `users`; `bookings` and `events` depend on `projects`. Backup format version increases; older backups restore with an empty projects section.

### Events on a project
`Event.ProjectId` (nullable, restrict). Event bookings get `ProjectId` of the event, no purpose, and the resource's hourly and daily price instead of 0, set in `SyncEventBookingsAsync`; each charged event booking gets a `Paid` payment row with the project, as user bookings do. Removing the project resets the price to 0 and adds a `NotPaid` row. The budget check runs in the event's saving transaction with the existing event bookings excluded. Income is computed on read: fees of registered registrations of events on the project whose latest payment is `Paid`. Remaining = budget + income − used − reserved. A booking's or registration's own charge to the same project and the income cancel out.

## Risks / Trade-offs

- [Sum query on every charge] → One indexed query on `ProjectId`; projects have few charges.
- [Members see remaining budget] → Intended, they need it to choose a project.
- [Promotion can overdraw nothing] → The fee was reserved at joining; a later budget cut by a manager can make the remaining budget negative, which is accepted.
- [Creator cannot fix typos] → Managers fix them; intended separation from the issue.
- [Bookings and events sections now pull in projects] → Small extra data in backups.

## Migration Plan

One migration: tables `Projects`, `ProjectMembers`, `ProjectHistory`; nullable columns on `Bookings` and `EventRegistrations`. Existing data needs no change. Rollback: restore the backup made before the update.
