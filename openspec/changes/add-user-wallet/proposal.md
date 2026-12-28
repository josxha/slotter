# Proposal

## Why

Users can pay bookings and event fees only in person or from a budget. Money that is refunded without paying it out, or paid in advance, has no place in Slotter and must be tracked outside. A wallet per user keeps this credit and pays bookings and registrations from it. Online payments (issue #65) can later top it up or pay what the wallet does not cover.

## What Changes

- New: every user has a wallet with a balance and a list of transactions (amount, time, acting user, reason, linked booking or registration). The balance never goes below 0.
- New permission "Manage wallets" in the new category "Wallets": view every wallet, credit it (e.g. top-up paid at the desk, refund) and debit it (e.g. payout, correction), each with a required reason.
- "Payment" on the booking page and when registering for an event or joining a waiting list offers "Wallet" with the balance when the balance is above 0. It can be chosen only if the balance covers the whole amount ("only <amount> left" otherwise). The field is now also shown without budgets when the user has a balance.
- **BREAKING (text)**: the choice "Pay yourself" is renamed "Pay later", since paying from the wallet is also paying oneself and online payment will follow.
- Paying from the wallet debits the amount; the booking or registration is "paid via wallet". An unpaid booking or registration can be paid from the wallet later on its page.
- Cancelling something paid via wallet refunds the amount to the wallet: cancelled bookings, cancelled or removed registrations, cancelled events, waiting-list entries that leave or wait in vain. Joining a waiting list via wallet debits the fee at once.
- Staff changes to a booking paid via wallet debit or refund the difference; "Pay later" in the edit form refunds the whole amount.
- New: holders of "Manage wallets" can refund a cancelled booking or registration that was marked "paid" by hand to the user's wallet, once; it then shows "refunded to wallet".
- Payment marks by hand are refused while an item is paid via wallet, as for budgets. "All bookings" gets the payment filter "paid via wallet".
- Pages: `/wallet` (own wallet, navigation entry "Wallet" for users with a transaction), `/wallets` (users with balance, search) and `/wallets/{user}` for holders of "Manage wallets".
- Every transaction is recorded in the event log.
- Deleting an account deletes its wallet; the delete dialog shows a balance above 0.
- Backups get a section "wallets".

Out of scope: online payment and top-up via SumUp (#65), paying part of an amount from the wallet, material shop purchases (not merged yet), wallet figures in statistics, overdrawing a wallet.

## Capabilities

### New Capabilities

- `wallets`: wallet, balance, transactions, permission, paying via wallet, refunds, deleted accounts.
- `wallets-ui`: own wallet page, staff wallet pages and navigation entry.

### Modified Capabilities

- `bookings`: payment status "paid via wallet" and "refunded to wallet".
- `booking-ui`: wallet in "Payment", "Pay later", sources with too little left, staff edit form, pay later from the wallet, payment filter.
- `event-registration`: payment mark refused for registrations paid via wallet; "refunded to wallet".
- `event-registration-ui`: wallet in "Payment" when registering or joining the waiting list, pay later from the wallet.
- `backups`: new section "wallets" and its dependencies.
- `user-management-ui`: delete dialog shows the wallet balance.

## Impact

- New tables for wallet transactions; payments get an optional wallet reference (migration, no data changes).
- Booking, registration, waiting-list and event services debit and refund in their saving transaction.
- New pages `/wallet`, `/wallets`, `/wallets/{user}`, navigation entries, resx strings (en, de), event types, user deletion participant, backup section.
- Docs: new feature page `docs/features/wallets.md`, README/docs index, privacy data inventory (transactions).
