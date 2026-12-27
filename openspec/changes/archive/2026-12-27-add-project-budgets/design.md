# Design

## Context

Bookings store their total; event registrations store their fee at registration time. Payment marks live in `Payments` (one row per status change, booking or registration). Writing transactions are serialized by `WriteLock`, so a check and the save in one transaction see a consistent sum. History uses `FieldHistory` (old/new value per field), business events go through `IEventRecorder`.

## Goals / Non-Goals

**Goals:**
- One budget check used by booking creation, booking change, registration and waiting-list joining.
- Charges derived from bookings and registrations, so cancelling releases a charge without extra bookkeeping.

**Non-Goals:**
- No ledger of manual top-ups or corrections; managers change the amount.
- No currency per budget; the configured currency applies.

## Decisions

### Charge: chosen budget on the booking, payment row for "paid"
`Booking` and `EventRegistration` get `BudgetId` (nullable FK, restrict on delete) and `BudgetPurpose` (max 200): the chosen payment source. `Budget.PurposeMode` (`Required`, `Optional`, `None`) decides whether the purpose is checked, may be empty or is dropped; `PaymentBudget` carries it to the payment choice. A charge also writes a `Payment` row with status `Paid` and the new nullable `BudgetId`; the payment status logic (newest row) then shows "paid via <budget>" without special cases. Removing a charge writes a `NotPaid` row. The amount is the booking total or the registration fee, already stored.
- Alternative: a `BudgetCharges` table with its own amount. Rejected: the amount would duplicate the total and need updating on every booking change.
- Alternative: budget only on the payment row. Rejected: waiting-list reservations have no payment yet and still need the budget.
- Restrict on delete enforces "delete only without charges" in the database too.

### Used amount computed on read
Used amount = sum of totals of non-cancelled charged bookings plus fees of registered registrations with a budget. Reserved = fees of waiting entries with a budget. Computed by `BudgetCharges.BalancesAsync` for one or many budgets with one query per table, grouped in memory; income = paid fees of registered participants of events on the budget. No cached balance column.
- Alternative: balance column updated on each charge. Rejected: every cancel, change, removal and account deletion path would have to update it.

### Budget check inside the saving transaction
`BudgetRules.Check(budget, balance, userId, span, today, amount)` (domain, no EF) returns "not available" or "budget exceeded"; `BudgetRules.CheckKept` is used when a changed booking, or an event with the same responsible user, keeps its budget: only the span within the period and, if the amount grew, the budget count. `BudgetSpan` holds the first day and the day of the last moment (end minus one tick), so a booking ending at midnight after the last day still lies within. `BudgetCharges.ProblemsAsync` maps both to `BookingProblem`s (purpose, amount, budget) for the booking, registration and event services; the balance passed in leaves out the item being changed. The booking and registration services load the budget and the used sum inside the transaction that saves, after `WriteLock` is taken, so two concurrent charges cannot both pass. Problems are reported like other booking problems (`BookingProblem`), with the budget name.

### Permissions and categories
New permissions `CreateBudgets`, `ManageBudgets`, `AllowBudgetOverdrafts` in a new category `Budgets`. `BudgetService` checks them; pages use `[Authorize]` for `/budgets/new` (Create or Manage, policy `CreateOrManageBudgets`) and `/budgets/{id}/edit` (`ManageBudgets`). `/budgets` and `/budgets/{id}` need only sign-in; the service decides visibility ("not found").

### Navigation entry for members
The nav entry depends on data (owner, member, creator), not only on a permission. `NavMenu` asks `BudgetService.HasOwnBudgetsAsync(userId)` (owner, member or creator; one indexed query per render of the menu, not cached, so a new membership shows without signing in again) in addition to the permission check.

### Budget history
`BudgetChanges` table (entity `BudgetChange`) like the event history: kind (created, changed), time, acting user, field changes as JSON (`BudgetHistory`). Owner and members are recorded as user ids, shown with the current name, so deleted accounts leave no name. Deleting a budget deletes its history; the event log keeps "budget deleted".

### Payment marks and charges
"Mark as paid / not paid" is refused while `BudgetId` is set. The payment choice is a list of sources ("Pay yourself", budgets) so card payment and credit balances can be added as further sources later.

### Waiting-list reservations
Waiting entries keep their fee and budget from joining; they count as reserved. `EventRegistrationService.PromoteAsync` writes the paid `Payment` row via the budget when it promotes an entry, without a budget check. Ended, removed and cancelled entries drop out of the reserved sum by status.

### Deleted accounts
`BudgetDeletionParticipant` removes memberships and nulls `OwnerId`/`CreatedById`. Charges follow their booking or registration (deleted or anonymized by the existing participants).

### Backups
New section `budgets` (tables budgets, members, history) depending on `users`; `bookings` and `events` depend on `budgets`. Backup format version increases; older backups restore with an empty budgets section.

### Events on a budget
`Event.BudgetId` (nullable, restrict). Event bookings get `BudgetId` of the event, no purpose, and the resource's hourly and daily price instead of 0, set in `SyncEventBookingsAsync`; each charged event booking gets a `Paid` payment row with the budget, as user bookings do. Removing the budget resets the price to 0 and adds a `NotPaid` row. The budget check runs in the event's saving transaction with the existing event bookings excluded. Income is computed on read: fees of registered registrations of events on the budget whose latest payment is `Paid`. Remaining = budget + income − used − reserved. A booking's or registration's own charge to the same budget and the income cancel out.

## Risks / Trade-offs

- [Sum query on every charge] → One indexed query on `BudgetId`; budgets have few charges.
- [Members see remaining amount] → Intended, they need it to choose a budget.
- [Promotion can overdraw nothing] → The fee was reserved at joining; a later budget cut by a manager can make the remaining amount negative, which is accepted.
- [Creator cannot fix typos] → Managers fix them; intended separation from the issue.
- [Bookings and events sections now pull in budgets] → Small extra data in backups.

## Migration Plan

One migration: tables `Budgets`, `BudgetMembers`, `BudgetHistory`; nullable columns on `Bookings` and `EventRegistrations`. Existing data needs no change. Rollback: restore the backup made before the update.
