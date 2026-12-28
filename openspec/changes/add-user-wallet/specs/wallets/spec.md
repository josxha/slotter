# Spec Delta

## Purpose

A credit balance per user that pays bookings and event registrations, receives refunds and is credited or debited by staff.

## ADDED Requirements

### Requirement: Wallet permission
The permission catalog SHALL contain "Manage wallets" in the category "Wallets".

#### Scenario: Permission offered
- **WHEN** an authorized user opens the permission selection of a role
- **THEN** the category "Wallets" offers "Manage wallets"

### Requirement: Wallet and balance
Every account SHALL have a wallet in the configured currency. Its balance SHALL be the sum of its transactions, starting at 0. No transaction SHALL make the balance negative; such a transaction SHALL be rejected with "Wallet: balance too low (balance <amount>)". The check SHALL also hold for concurrent transactions.

#### Scenario: New account
- **WHEN** "jdoe" signs in for the first time
- **THEN** the wallet of "jdoe" has balance 0.00 and no transactions

#### Scenario: Debit above the balance
- **GIVEN** the wallet of "jdoe" has balance 10.00
- **WHEN** "office" debits 12.00 from the wallet of "jdoe" with reason "Payout"
- **THEN** the debit is rejected with "Wallet: balance too low (balance 10.00)"

### Requirement: Transaction content
A transaction SHALL store its kind ("credit", "debit", "payment", "refund"), its amount (above 0, 2 decimals; credits and refunds add, debits and payments subtract), the time, the acting user, a reason (at most 200 characters) and, for payments and refunds, the booking or registration. Transactions SHALL NOT be changed or deleted, except with their account.

#### Scenario: Payment linked to the booking
- **GIVEN** the wallet of "jdoe" has balance 50.00
- **WHEN** "jdoe" books "Laser cutter" with total 12.00 and pays via wallet
- **THEN** the wallet of "jdoe" has a transaction "payment" of 12.00 linked to the booking and balance 38.00

### Requirement: Credit and debit by staff
Holders of "Manage wallets" SHALL credit or debit any wallet with an amount and a required reason, e.g. a top-up paid at the desk or a payout. Others SHALL NOT change a wallet except by paying and refunds.

#### Scenario: Top-up at the desk
- **GIVEN** "office" holds "Manage wallets"
- **WHEN** "office" credits 50.00 to the wallet of "jdoe" with reason "Cash top-up"
- **THEN** the wallet of "jdoe" has balance 50.00 and a transaction "credit" by "office" with reason "Cash top-up"

#### Scenario: Without permission
- **GIVEN** "jdoe" holds no permission
- **WHEN** "jdoe" tries to credit 50.00 to the own wallet
- **THEN** the credit is rejected and the balance is unchanged

### Requirement: Pay via wallet
The user a booking or registration is for SHALL pay its whole total or fee from their wallet, when saving it or later while it is "not paid" and not cancelled. Holders of "Book for others" SHALL do the same for bookings they make or change for others. Paying SHALL add a transaction "payment" and set the payment status "paid via wallet" with the time and acting user. Parts of an amount SHALL NOT be paid from the wallet.

#### Scenario: Pay an unpaid booking later
- **GIVEN** "jdoe" has a booking with total 12.00 that is "not paid" and the wallet has balance 20.00
- **WHEN** "jdoe" pays the booking via wallet
- **THEN** the booking is "paid via wallet" and the wallet has balance 8.00

#### Scenario: Balance too low
- **GIVEN** "jdoe" has a wallet with balance 10.00
- **WHEN** "jdoe" books with total 12.00 and pays via wallet
- **THEN** the booking is rejected with "Wallet: balance too low (balance 10.00)"

### Requirement: Refund on cancellation
When a booking or registration paid via wallet is cancelled, removed or its event cancelled, its amount SHALL be refunded to the wallet with a transaction "refund" and the payment status SHALL become "refunded to wallet".

#### Scenario: Cancelled booking
- **GIVEN** "jdoe" has a booking with total 12.00 paid via wallet and the wallet has balance 8.00
- **WHEN** the booking is cancelled
- **THEN** the wallet of "jdoe" has balance 20.00 and the booking shows "refunded to wallet"

#### Scenario: Event cancelled
- **GIVEN** "jdoe" registered for a workshop with fee 20.00 paid via wallet
- **WHEN** the workshop is cancelled
- **THEN** the wallet of "jdoe" has a transaction "refund" of 20.00 linked to the registration

### Requirement: Waiting list via wallet
Joining a waiting list via wallet SHALL pay the fee at once, checked like a payment. Getting a place SHALL keep the payment. Leaving the list, being removed or waiting in vain SHALL refund the fee.

#### Scenario: Waiting in vain
- **GIVEN** "jdoe" waits for a workshop with fee 20.00 paid via wallet
- **WHEN** the workshop starts and "jdoe" got no place
- **THEN** the fee is refunded to the wallet of "jdoe"

### Requirement: Changing a booking paid via wallet
When a holder of "Book for others" changes a booking paid via wallet, the difference to the recomputed total SHALL be paid from or refunded to the wallet; a payment above the balance SHALL be rejected. Choosing "Pay later" SHALL refund the whole amount and make the booking "not paid".

#### Scenario: Longer booking
- **GIVEN** "jdoe" has a booking with total 12.00 paid via wallet and the wallet has balance 10.00
- **WHEN** "assistant" extends the booking so that its total is 20.00
- **THEN** the booking is saved, still "paid via wallet", and the wallet has balance 2.00

### Requirement: Refund of items paid by hand
Holders of "Manage wallets" SHALL refund a cancelled booking or registration that was marked "paid" by hand to the wallet of its user, with a transaction "refund" of its total or fee. It SHALL then show "refunded to wallet" and SHALL NOT be refunded again.

#### Scenario: Refund a booking paid at the desk
- **GIVEN** "jdoe" had a booking with total 12.00 marked "paid" that is cancelled
- **WHEN** "office" refunds it to the wallet
- **THEN** the wallet of "jdoe" has balance 12.00 more and the booking shows "refunded to wallet"

#### Scenario: Not cancelled
- **GIVEN** "jdoe" has a paid booking that is not cancelled
- **WHEN** "office" tries to refund it to the wallet
- **THEN** the refund is rejected

### Requirement: Wallet events
Every transaction SHALL be recorded in the event log as "wallet credited", "wallet debited", "wallet payment" or "wallet refund" with the wallet's user, the acting user and the amount.

#### Scenario: Credit logged
- **WHEN** "office" credits 50.00 to the wallet of "jdoe"
- **THEN** the event log contains "wallet credited" naming "office", "jdoe" and 50.00

### Requirement: Viewing a wallet
Every user SHALL view their own wallet with balance and transactions. Holders of "Manage wallets" SHALL view every wallet. Others SHALL get "not found".

#### Scenario: Someone else's wallet
- **GIVEN** "ben" holds no permission
- **WHEN** "ben" opens the wallet of "jdoe"
- **THEN** "not found" is shown

### Requirement: Wallets of deleted accounts
Deleting an account SHALL delete its wallet and transactions. Bookings and registrations that remain SHALL keep their payment status.

#### Scenario: Account with balance deleted
- **GIVEN** the wallet of "ben" has balance 15.00
- **WHEN** an administrator deletes "ben"
- **THEN** the wallet of "ben" and its transactions no longer exist
