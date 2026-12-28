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
Table `WalletTransactions` (entity `WalletTransaction`): `UserId` (cascade on account deletion), `Kind` (`Credit`, `Debit`, `Payment`, `Refund`), `Amount` (positive, `numeric(12,2)`), `At`, `ById` (nullable, set null), `Reason` (max 200), `BookingId`/`EventRegistrationId` (nullable, set null). Balance = sum of signed amounts, read in the saving transaction. No wallet table: an account without rows has balance 0.
- Alternative: compute the balance from bookings paid via wallet, as budgets do. Rejected: staff credits, debits and refunds of items paid by hand have no booking to derive from, and a later change of the booking total would silently change the balance.
- Alternative: balance column on the user. Rejected: duplicates the ledger; one indexed sum per user is cheap.

### Payments become amounts
`Payment` rows change from status entries to amounts: `Source` (`Manual`, `Budget`, `Wallet`), `Amount` (signed; refunds and removals are negative), `Details` (max 200, manual only), `At`, `ById`, `BudgetId`. Paid amount = sum per booking or registration; status = paid (≥ total), otherwise not paid with open amount = total − paid. `PaymentStatus` stays as a computed value (`NotPaid`, `Paid`), plus "refunded to wallet" when a refund exists. "Mark as paid" writes a `Manual` row of the open amount; "Mark as not paid" writes a negative `Manual` row of the manual sum. Migration: the newest status row per item becomes one row (`Paid` → amount = total or fee, source `Budget` if `BudgetId` set, else `Manual`; `NotPaid` → no row); old rows are dropped.
- Alternative: keep status rows and add a separate wallet amount column. Rejected: partial payments from several sources need amounts per source, and a provider (#65) would be one more source.

### Wallet payments in the saving transaction
`WalletRules.Pay(balance, open)` (domain, no EF) returns min(balance, open), or "balance too low" at balance 0. `WalletService.PayAsync`/`RefundAsync` take the open context and are called by `BookingService`, `EventRegistrationService` (register, cancel, remove, waiting list leave/vain), event cancellation and booking change inside their transaction after `WriteLock`, so concurrent payments cannot overdraw. Each writes a `WalletTransaction` and the matching `Payment` row.

### Changing a paid booking
After recomputing the total, an excess of payments over the total is refunded to the wallet (one `Refund` transaction, negative `Payment` row of the source, wallet part first, then manual). A higher total leaves the rest open. Turning off "Use wallet balance" refunds the wallet part; choosing a budget refunds all payments to the wallet and charges the budget.

### Waiting list
The wallet part of the fee is paid when joining; promotion keeps it. Leaving, removal and waiting in vain refund it. Unlike budgets there is no "reserved" state, because the money leaves the wallet at once and the user sees it in the ledger.

### Refund of manual payments
Allowed once, for cancelled bookings or registrations with a manual sum above 0 and no earlier manual refund. Writes a `Refund` transaction and a negative `Manual` payment row with reason "refunded to wallet".

### Payment choice: source plus wallet switch
"Payment" chooses the source (`Manual` or a budget); "Use wallet balance" is a separate switch that only applies to `Manual`. A budget pays the whole amount, so the switch is hidden and combining a budget with the wallet is not supported (rare case, and it would need a split rule between someone else's money and the user's own). Without budgets the source field is hidden and only the switch shows. The switch is off by default so the balance is never used by accident. A later provider (#65) becomes a further way to pay the manual rest.
- Alternative: "Wallet" as one more entry in the source list. Rejected: wallet and manual are paid together, which a single choice cannot express.

### "Manual"
The choice "Pay yourself" is renamed "Manual" (resx `Payment_PayYourself` → `Payment_Manual`). The spec scenario keeps its title "Pay yourself" because OpenSpec cannot rename a scenario in a MODIFIED block.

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
- [Payment rows change meaning] → One migration converts the newest status row per item; budget, statistics and filters read the computed status through one query helper (`PaymentQueries`).

## Open Questions

- One permission "Manage wallets" or split into "View wallets" and "Manage wallets"? Proposed: one.
- Payment details required for manual payments? Proposed: optional.
- Should users cancelling their own booking after the deadline be refunded? Proposed: refunds follow cancellations; there is no partial refund or cancellation fee.
