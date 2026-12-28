# Design

## Context

Payment status lives in `Payments` (one row per status change of a booking or registration; the newest row counts). Budgets add `BudgetId` to bookings, registrations and payment rows and compute their balance on read (decision 064). Writing transactions are serialized by `WriteLock`. The payment choice on the booking and event pages is a list of sources ("Pay yourself", budgets) built for further sources.

## Goals / Non-Goals

**Goals:**
- A wallet balance that staff can credit and debit, that pays bookings and registrations and receives refunds.
- One wallet service used by booking, registration, waiting-list, event cancellation and staff pages.
- A ledger that later online payments (#65) can add top-ups to.

**Non-Goals:**
- No online payment provider, no partial payments, no overdraft, no currency per wallet.
- No wallet figures in statistics.

## Decisions

### Ledger instead of a computed balance
Table `WalletTransactions` (entity `WalletTransaction`): `UserId` (cascade on account deletion), `Kind` (`Credit`, `Debit`, `Payment`, `Refund`), `Amount` (positive, `numeric(12,2)`), `At`, `ById` (nullable, set null), `Reason` (max 200), `BookingId`/`EventRegistrationId` (nullable, set null). Balance = sum of signed amounts, read in the saving transaction. No wallet table: an account without rows has balance 0.
- Alternative: compute the balance from bookings paid via wallet, as budgets do. Rejected: staff credits, debits and refunds of items paid by hand have no booking to derive from, and a later change of the booking total would silently change the balance.
- Alternative: balance column on the user. Rejected: duplicates the ledger; one indexed sum per user is cheap.

### Payment rows mark the source
`Payment` gets `Source` (`Manual`, `Budget`, `Wallet`) replacing the implicit "BudgetId set" check, and the new status `Refunded`. "Paid via wallet" = newest row `Paid` with source `Wallet`; "refunded to wallet" = newest row `Refunded`. The manual mark is refused when the newest row's source is not `Manual`.
- Alternative: only a `WalletTransaction` link without payment row. Rejected: lists, filters and history already read the payment rows.

### Wallet check and write in the saving transaction
`WalletRules.Check(balance, amount)` (domain, no EF) returns "balance too low". `WalletService.PayAsync`/`RefundAsync` take the open context and are called by `BookingService`, `EventRegistrationService` (register, cancel, remove, waiting list leave/vain), event cancellation and booking change inside their transaction after `WriteLock`, so concurrent payments cannot both pass. Problems are reported as `BookingProblem` with source "Wallet".

### Changing a booking paid via wallet
The difference between old and new total is written as one `Payment` (more) or `Refund` (less) transaction linked to the booking. Switching to "Pay later" or a budget refunds the whole amount; switching from "Pay later" to wallet pays the whole amount.

### Waiting list
The fee is paid when joining (payment row `Paid`, source `Wallet`); promotion keeps it. Leaving, removal and waiting in vain refund it. Unlike budgets there is no "reserved" state, because the money leaves the wallet at once and the user sees it in the ledger.

### Refund of items paid by hand
Allowed once, for cancelled bookings or registrations whose newest payment row is `Paid` with source `Manual`. Writes a `Refund` transaction and a payment row `Refunded`.

### "Pay later"
The choice "Pay yourself" is renamed "Pay later" (resx `Payment_PayYourself` → `Payment_PayLater`). The spec scenario keeps its title "Pay yourself" because OpenSpec cannot rename a scenario in a MODIFIED block.

### Permission and pages
Permission `ManageWallets` in the new category `Wallets`. `/wallet` needs sign-in; `/wallets` and `/wallets/{userId}` need `ManageWallets`. The nav entry "Wallet" depends on data (`WalletService.HasTransactionsAsync`), like the budgets entry.

### Deleted accounts
`WalletDeletionParticipant` deletes the transactions (cascade covers it; the participant exists for the delete dialog's balance query). Payment rows of remaining bookings stay.

### Backups
New section `wallets` (transactions) depending on `users`, `bookings` and `events`. Backup format 16 → next free number when this pull request merges; older backups restore with an empty section.

### Event log
Event types `WalletCredited`, `WalletDebited`, `WalletPayment`, `WalletRefund`, resx `Event_Wallet_*`.

## Risks / Trade-offs

- [Balance lost on account deletion] → The delete dialog shows the balance; staff can debit it as payout first.
- [Many paths cancel registrations] → One `WalletService.RefundAsync` called from each path; tests per path (cancel, remove, event cancelled, minimum participants, waiting in vain).
- [Payment source column replaces the budget check] → Migration sets `Source = Budget` where `BudgetId` is set, else `Manual`.

## Open Questions

- One permission "Manage wallets" or split into "View wallets" and "Manage wallets"? Proposed: one.
- Should users cancelling their own booking after the deadline be refunded? Proposed: refunds follow cancellations; there is no partial refund or cancellation fee.
