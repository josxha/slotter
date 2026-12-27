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

### Charge as columns on booking and registration
`Booking` and `EventRegistration` get `ProjectId` (nullable FK, restrict on delete) and `ProjectPurpose` (max 200). The amount is the booking total or the registration fee, already stored.
- Alternative: a `ProjectCharges` table with its own amount. Rejected: the amount would duplicate the total and need updating on every booking change.
- Restrict on delete enforces "delete only without charges" in the database too.

### Used budget computed on read
Used budget = sum of totals of non-cancelled charged bookings plus fees of registrations with status registered or waiting. Computed by one query per project (list page: grouped query). No cached balance column.
- Alternative: balance column updated on each charge. Rejected: every cancel, change, removal and account deletion path would have to update it.

### Budget check inside the saving transaction
`ProjectBudget.Check(project, userId, start, amount, excludedBookingId)` (domain, no EF) returns the problems "not available" or "budget exceeded". The booking and registration services load the project and the used sum inside the transaction that saves, after `WriteLock` is taken, so two concurrent charges cannot both pass. Problems are reported like other booking problems (`BookingProblem`), with the project name.

### Permissions and categories
New permissions `CreateProjects`, `ManageProjects`, `AllowProjectOverdrafts` in a new category `Projects`. `ProjectService` checks them; pages use `[Authorize]` for `/projects/new` (Create or Manage, policy `CreateOrManageProjects`) and `/projects/{id}/edit` (`ManageProjects`). `/projects` and `/projects/{id}` need only sign-in; the service decides visibility ("not found").

### Navigation entry for members
The nav entry depends on data (owner, member, creator), not only on a permission. `NavMenu` asks `ProjectService.HasVisibleProjectsAsync(userId)` (cached per circuit) in addition to the permission check.

### Project history
`ProjectHistoryEntry` table like `EventHistory`: kind (created, changed), time, acting user, field changes as JSON via `FieldHistory`. Members are recorded as one field with the sorted list of user names. Deleting a project deletes its history; the event log keeps "project deleted".

### Payment marks and charges
Charged bookings and registrations have no payment status. Existing `Payments` rows stay untouched when a charge is added later; the status display and the "mark as paid" action check `ProjectId` first. Removing a charge brings back the previous payment status (rows are kept).

### Waiting list counts
Waiting-list entries keep their fee from joining and count against the budget from joining. Promotion therefore never fails for budget reasons.

### Deleted accounts
`ProjectDeletionParticipant` removes memberships and nulls `OwnerId`/`CreatedById`. Charges follow their booking or registration (deleted or anonymized by the existing participants).

### Backups
New section `projects` (tables projects, members, history) depending on `users`; `bookings` and `events` depend on `projects`. Backup format version increases; older backups restore with an empty projects section.

## Risks / Trade-offs

- [Sum query on every charge] → One indexed query on `ProjectId`; projects have few charges.
- [Members see remaining budget] → Intended, they need it to choose a project.
- [Creator cannot fix typos] → Managers fix them; intended separation from the issue.
- [Bookings and events sections now pull in projects] → Small extra data in backups.

## Migration Plan

One migration: tables `Projects`, `ProjectMembers`, `ProjectHistory`; nullable columns on `Bookings` and `EventRegistrations`. Existing data needs no change. Rollback: restore the backup made before the update.
