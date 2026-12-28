# Proposal

## Why

Users can pay bookings and event fees only in person or from a budget. Money that is refunded without paying it out, or paid in advance, has no place in Slotter and must be tracked outside. A wallet per user keeps this credit and pays bookings and registrations from it. Online payments (issue #65) can later top it up or pay what the wallet does not cover.

## What Changes

- New: every user has a wallet with a balance and a list of transactions (amount, time, acting user, reason, linked booking or registration). The balance never goes below 0.
- New permission "Manage wallets" in the new category "Wallets": view every wallet, credit it (e.g. top-up paid at the desk, refund) and debit it (e.g. payout, correction), each with a required reason.
- Payments become amounts: a booking or registration is paid either by a budget charge or by the wallet balance plus a manual payment of the rest. It is "paid" once the total is covered, otherwise "not paid" with the open amount.
- **BREAKING (text)**: the choice "Pay yourself" is renamed "Manual": paid outside Slotter, e.g. at the desk. It stays the default without budgets or wallet; online payment providers can join later.
- With manual payment and a balance above 0, the booking page, event registration and waiting-list joining offer the switch "Use wallet balance (<balance>)", off by default. The wallet pays the total or its whole balance; the rest stays open for a manual payment ("8.00 from wallet, 4.00 to pay"). Budgets are not combined with the wallet, so the switch is hidden when a budget is chosen.
- An open amount can be paid from the wallet later on the booking or event page.
- "Mark as paid" records a manual payment of the open amount with optional "Payment details" (e.g. a transaction ID), shown to staff and in the history. "Mark as not paid" removes manual payments.
- Cancelling refunds the wallet part to the wallet: cancelled bookings, cancelled or removed registrations, cancelled events, waiting-list entries that leave or wait in vain. Joining a waiting list via wallet pays at once.
- A change that lowers a booking's total below its payments refunds the excess to the wallet; a higher total leaves the difference open, or the wallet pays it while "Use wallet balance" is on.
- New: holders of "Manage wallets" can refund the manual payments of a cancelled booking or registration to the user's wallet, once ("refunded to wallet").
- "All bookings" filters also by "paid from the wallet".
- Pages: `/wallet` (own wallet, navigation entry "Wallet" for users with a transaction), `/wallets` (users with balance, search) and `/wallets/{user}` for holders of "Manage wallets".
- Every transaction is recorded in the event log.
- Deleting an account deletes its wallet; the delete dialog shows a balance above 0.
- Backups get a section "wallets".

Out of scope: online payment and top-up via SumUp (#65), material shop purchases (not merged yet), wallet figures in statistics, overdrawing a wallet, combining a budget with other sources.

## Capabilities

### New Capabilities

- `wallets`: wallet, balance, transactions, permission, paying via wallet, refunds, deleted accounts.
- `wallets-ui`: own wallet page, staff wallet pages and navigation entry.

### Modified Capabilities

- `bookings`: payment status by paid amount with open amount, manual payments with payment details.
- `booking-ui`: "Manual" in "Payment", "Use wallet balance", staff edit form, pay later from the wallet, payment list and filters.
- `event-registration`: payment mark records the open amount as manual payment with payment details.
- `event-registration-ui`: "Use wallet balance", pay later from the wallet, payments and payment details in the participant list.
- `backups`: new section "wallets" and its dependencies.
- `user-management-ui`: delete dialog shows the wallet balance.

## Impact

- New table for wallet transactions; payments get source, amount and payment details (migration converts existing payment marks).
- Booking, registration, waiting-list and event services debit and refund in their saving transaction.
- New pages `/wallet`, `/wallets`, `/wallets/{user}`, navigation entries, resx strings (en, de), event types, user deletion participant, backup section.
- Docs: new feature page `docs/features/wallets.md`, README/docs index, privacy data inventory (transactions).
