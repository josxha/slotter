## MODIFIED Requirements

### Requirement: Payment status on booking pages
The details page and the views "My bookings" and "All bookings" SHALL show the payment status, with the budget for "paid via <budget>" and the open amount for "partly paid". The details page SHALL list the payments with source and amount and offer "Mark as paid" (with "Payment details") or "Mark as not paid" to holders of "Book for others" for bookings not charged to a budget. "All bookings" SHALL filter by: all, paid, partly paid, not paid, paid via a budget, paid via wallet.

#### Scenario: Filter not paid
- **GIVEN** "desk" holds "View bookings"; one booking with total 12.00 is paid and one is not
- **WHEN** "desk" filters "All bookings" by "not paid"
- **THEN** only the unpaid booking is listed

#### Scenario: Payment status of an own booking
- **GIVEN** "jdoe" has a paid booking
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the booking shows "paid"

#### Scenario: Filter charged bookings
- **GIVEN** "desk" holds "View bookings"; one booking is charged to "Drone prototype" and one is not paid
- **WHEN** "desk" filters "All bookings" by "paid via a budget"
- **THEN** only the charged booking is listed with "paid via Drone prototype"

#### Scenario: Filter partly paid bookings
- **GIVEN** "desk" holds "View bookings"; one booking with total 12.00 has 8.00 paid via wallet and one is paid
- **WHEN** "desk" filters "All bookings" by "partly paid"
- **THEN** only the first booking is listed with 4.00 open

### Requirement: Payment choice on the booking page
If the total is above 0 and the user the booking is for may charge at least one budget for its time or has a wallet balance above 0, the details step SHALL ask for the required "Payment", without a preselected choice: "Manual" (paid outside Slotter), "Wallet" with the balance, or one of these budgets with its remaining amount. With a budget chosen, it SHALL ask for "Purpose" (see budgets, "Purpose of a charge"). Otherwise the payment is manual without asking.

#### Scenario: Charge a booking
- **GIVEN** "jdoe" is a member of "Drone prototype" with 400.00 remaining and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" chooses "Drone prototype" in "Payment", enters the purpose "Print prototype" and saves
- **THEN** the details page of the booking shows "paid via Drone prototype" and "Print prototype"

#### Scenario: Pay yourself
- **GIVEN** "jdoe" is a member of "Drone prototype"
- **WHEN** "jdoe" chooses "Manual" in "Payment" for a booking with total 12.00 and saves
- **THEN** the details page of the booking shows "not paid"

#### Scenario: Pay from the wallet
- **GIVEN** "jdoe" belongs to no budget, the wallet of "jdoe" has balance 20.00 and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" chooses "Wallet" in "Payment" and saves
- **THEN** the details page of the booking shows "paid" and a payment of 12.00 from the wallet

#### Scenario: No budget available
- **GIVEN** "anna" belongs to no budget and the wallet of "anna" has balance 0.00
- **WHEN** "anna" reaches the details step of a booking with total 12.00
- **THEN** no "Payment" field is shown

### Requirement: Budget in the staff edit form
`/bookings/{id}/edit` SHALL offer "Payment" ("Manual", "Wallet" with the balance of the booking's user and the budgets the booking's user may charge for its time, plus the current budget) and "Purpose", so that staff can set, change or remove the charge or pay the open amount from the wallet. The live check SHALL include the budget.

#### Scenario: Remove a charge
- **GIVEN** a booking of "jdoe" charged to "Drone prototype"
- **WHEN** "assistant" chooses "Manual" in "Payment" in the edit form and saves
- **THEN** the booking is no longer charged and shows "not paid"

## ADDED Requirements

### Requirement: Wallet with too little balance
If the wallet balance is below the amount, "Wallet" SHALL show how much the wallet pays and how much stays open for a manual payment, e.g. "8.00 from wallet, 4.00 manual".

#### Scenario: Balance below the total
- **GIVEN** the wallet of "jdoe" has balance 8.00
- **WHEN** "jdoe" reaches the details step of a booking with total 12.00
- **THEN** "Payment" offers "Wallet" with "8.00 from wallet, 4.00 manual"

### Requirement: Pay a booking later from the wallet
The details page of a booking that is not cancelled and not fully paid SHALL offer "Pay from wallet" with the amount it pays to the user it is for, if the wallet balance is above 0. Holders of "Manage wallets" SHALL get "Refund to wallet" on cancelled bookings with manual payments (see wallets, "Refund of manual payments"), with confirmation.

#### Scenario: Pay from the details page
- **GIVEN** "jdoe" has a booking with total 12.00 that is "not paid" and the wallet has balance 20.00
- **WHEN** "jdoe" opens the booking's details page and selects "Pay from wallet"
- **THEN** the details page shows "paid" and a payment of 12.00 from the wallet
