# Design

## Context

Payment status lives in `Payments` (one row per status change of a booking or registration; the newest row counts). Budgets add `BudgetId` to bookings, registrations and payment rows and compute their balance on read (decision 064). Writing transactions are serialized by `WriteLock`. The payment choice on the booking and event pages is a list of sources ("Pay yourself", budgets) built for further sources.

## Goals / Non-Goals

**Goals:**
- A wallet balance that staff can credit and debit, that pays bookings and registrations and receives refunds.
- One wallet service used by booking, registration, waiting-list, event cancellation and staff pages.
- A ledger that later online payments (#65) can add top-ups to, and payment amounts that a provider can add a source to.

**Non-Goals:**
- No online payment provider, no overdraft, no currency per wallet, no budget combined with other sources.
- No wallet figures in statistics.

## Decisions

### Ledger instead of a computed balance
Table `WalletTransactions` (entity `WalletTransaction`): `UserId` (cascade on account deletion), `Kind` (`Credit`, `Debit`, `Payment`, `Refund`), `Amount` (positive, `numeric(11,2)`), `At`, `ById` (nullable, set null), `Reason` (max 200), `BookingId`/`EventRegistrationId` (nullable, set null). Balance = sum of signed amounts, read in the saving transaction. No wallet table: an account without rows has balance 0.
- Alternative: compute the balance from bookings paid via wallet, as budgets do. Rejected: staff credits, debits and refunds of items paid by hand have no booking to derive from, and a later change of the booking total would silently change the balance.
- Alternative: balance column on the user. Rejected: duplicates the ledger; one indexed sum per user is cheap.

### Payment rows stay status snapshots
`Payment` rows keep their meaning (one row per change, the newest counts) and get three columns: `ManualAmount` and `WalletAmount` (`numeric(11,2)`, null on old rows) and `Details` (max 200). Writers take the wallet part from the `WalletTransactions` (payments minus refunds) and store it on each snapshot; readers take it from the newest snapshot. The status thus survives when the transactions are deleted with the account or left out of a restore. `PaymentRules.State(total, wallet, manual)` (domain, no EF) returns status, wallet part, manual part and open amount: paid when wallet + manual ≥ total, otherwise not paid with the open amount. `PaymentLedger.SyncAsync` writes a new row only when status, wallet part, manual amount or details change, so history and event log show each change once. "Mark as paid" sets the manual amount to manual + open; "Mark as not paid" sets it to 0. Old rows need no migration: a `Paid` row without `ManualAmount` counts as paid in full by hand.
- Alternative: payment rows as signed amounts per source (`Manual`, `Budget`, `Wallet`), status computed from their sum. Rejected during apply: every reader of the status (filters, statistics, budgets, backups, history) would change, and the data migration of existing rows would have to guess amounts for old `Paid` rows whose total changed later. Snapshots plus the wallet ledger give the same amounts with fewer changes.

### Wallet payments in the saving transaction
`WalletRules.PayAmount(balance, open)` returns min(balance, open); balance 0 is rejected with "balance too low". `WalletLedger` (balance, pay, refund) works on the caller's `DbContext`, so `BookingService` and `EventRegistrationService` pay inside the transaction that saves the booking or registration, after `WriteLock`; concurrent payments cannot overdraw. Each payment writes a `WalletTransaction` and a payment snapshot.

### Refunds on cancellation in one place
Bookings and registrations are cancelled on many paths (own cancellation, staff, event cancelled, minimum participants, removal, waiting in vain, account deletion of the booker). `WalletRefundInterceptor`, an EF `SaveChangesInterceptor` next to the `WriteLock` interceptor, finds bookings whose `CancelledAt` is set and registrations that change to cancelled or waiting ended, and adds the refund transaction, a payment snapshot and the event log entry in the same save. The options are registered for both `AddDbContext` and `AddDbContextFactory`, so the interceptor can run twice per save; it skips items that already have an added refund.
- Alternative: call a refund method on each path. Rejected: a new path (e.g. a later background job) would silently keep the money.

### Changing a paid booking
After recomputing the total, an excess of payments over the total is refunded to the wallet (one `Refund` transaction; the wallet part is reduced first, then the manual amount). A higher total leaves the rest open; with "Use wallet balance" on, the wallet pays it as far as the balance allows. Turning off "Use wallet balance" refunds the wallet part; choosing a budget refunds all payments to the wallet and charges the budget.

### Waiting list
The wallet part of the fee is paid when joining; promotion keeps it. Leaving, removal and waiting in vain refund it. Unlike budgets there is no "reserved" state, because the money leaves the wallet at once and the user sees it in the ledger.

### Refund of manual payments
Allowed once, for cancelled bookings or registrations with a manual amount above 0. Writes a `Refund` transaction marked `OfManualPayment` and a snapshot with manual amount 0, so it cannot be refunded again.

### Payment choice: source plus wallet switch
"Payment" chooses the source (`Manual` or a budget); "Use wallet balance" is a separate switch that only applies to `Manual`. A budget pays the whole amount, so the switch is hidden and combining a budget with the wallet is not supported (rare case, and it would need a split rule between someone else's money and the user's own). Without budgets the source field is hidden and only the switch shows. The switch is off by default so the balance is never used by accident. A later provider (#65) becomes a further way to pay the manual rest.
- Alternative: "Wallet" as one more entry in the source list. Rejected: wallet and manual are paid together, which a single choice cannot express.

### "Manual"
The choice "Pay yourself" is renamed "Manual" (resx `Payment_Self`). The spec scenario keeps its title "Pay yourself" because OpenSpec cannot rename a scenario in a MODIFIED block.

### Permission and pages
Permission `ManageWallets` in the new category `Wallets`. `/wallet` needs sign-in; `/wallets` and `/wallets/{userId}` need `ManageWallets`. The nav entry "Wallet" depends on data (`WalletService.HasTransactionsAsync`), like the budgets entry.

### Deleted accounts
`WalletDeletionParticipant` deletes the account's transactions and clears `ById` where the account acted. Payment rows of remaining bookings stay.

### Backups
New section `wallets` (transactions) depending on `users`, `bookings` and `events`. Backup format 19 (next free number when this pull request merges); older backups restore with an empty section.

### Event log
Category `Wallets` with types `Credited`, `Debited`, `Payment`, `Refund`, resx `Event_Wallets_*`, detail `Amount`. Bookings and registrations also record a payment change when the wallet pays.

## Risks / Trade-offs

- [Balance lost on account deletion] → The delete dialog shows the balance; staff can debit it as payout first.
- [Many paths cancel registrations] → One `WalletService.RefundAsync` called from each path; tests per path (cancel, remove, event cancelled, minimum participants, waiting in vain).
- [Refunds hidden in an interceptor] → Covered by tests per cancellation path; the interceptor only reacts to the cancel state, not to deletes.

## Open Questions

None. Decided: one permission "Manage wallets"; payment details optional; refunds follow every cancellation, without fee.
