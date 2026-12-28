## MODIFIED Requirements

### Requirement: Payment status on booking pages
The details page and the views "My bookings" and "All bookings" SHALL show the payment status of bookings that have one, with the budget for "paid via <budget>". The details page SHALL offer "Mark as paid" or "Mark as not paid" to holders of "Book for others" for bookings not charged to a budget and not paid via wallet. "All bookings" SHALL filter by payment status: all, paid, not paid, paid via a budget, paid via wallet.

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

#### Scenario: Filter bookings paid via wallet
- **GIVEN** "desk" holds "View bookings"; one booking is paid via wallet and one is not paid
- **WHEN** "desk" filters "All bookings" by "paid via wallet"
- **THEN** only the booking paid via wallet is listed

### Requirement: Payment choice on the booking page
If the total is above 0 and the user the booking is for may charge at least one budget for its time (see budgets, "Who may charge a budget") or has a wallet balance above 0, the details step SHALL ask for the required "Payment", without a preselected choice: "Pay later", "Wallet" with the balance, or one of these budgets with its remaining amount. With a budget chosen, it SHALL ask for "Purpose" (see budgets, "Purpose of a charge"). Otherwise the field SHALL NOT be shown and the user pays later.

#### Scenario: Charge a booking
- **GIVEN** "jdoe" is a member of "Drone prototype" with 400.00 remaining and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" chooses "Drone prototype" in "Payment", enters the purpose "Print prototype" and saves
- **THEN** the details page of the booking shows "paid via Drone prototype" and "Print prototype"

#### Scenario: Pay yourself
- **GIVEN** "jdoe" is a member of "Drone prototype"
- **WHEN** "jdoe" chooses "Pay later" in "Payment" for a booking with total 12.00 and saves
- **THEN** the details page of the booking shows "not paid"

#### Scenario: Pay from the wallet
- **GIVEN** "jdoe" belongs to no budget, the wallet of "jdoe" has balance 20.00 and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" chooses "Wallet" in "Payment" and saves
- **THEN** the details page of the booking shows "paid via wallet"

#### Scenario: No budget available
- **GIVEN** "anna" belongs to no budget and the wallet of "anna" has balance 0.00
- **WHEN** "anna" reaches the details step of a booking with total 12.00
- **THEN** no "Payment" field is shown

### Requirement: Budget in the staff edit form
`/bookings/{id}/edit` SHALL offer "Payment" ("Pay later", "Wallet" with the balance of the booking's user and the budgets the booking's user may charge for its time, plus the current budget) and "Purpose", so that staff can set, change or remove the charge or the wallet payment. The live check SHALL include the budget and the wallet.

#### Scenario: Remove a charge
- **GIVEN** a booking of "jdoe" charged to "Drone prototype"
- **WHEN** "assistant" chooses "Pay later" in "Payment" in the edit form and saves
- **THEN** the booking is no longer charged and shows "not paid"

## ADDED Requirements

### Requirement: Wallet with too little balance
"Wallet" SHALL be listed in "Payment" but SHALL NOT be selectable if the balance is below the amount, with "only <amount> left".

#### Scenario: Balance below the total
- **GIVEN** the wallet of "jdoe" has balance 10.00
- **WHEN** "jdoe" reaches the details step of a booking with total 12.00
- **THEN** "Payment" lists "Wallet" with "only 10.00 left" and it cannot be chosen

### Requirement: Pay a booking later from the wallet
The details page of a booking that is "not paid" and not cancelled SHALL offer "Pay from wallet" with the amount and the balance to the user it is for, if the balance covers the total. Holders of "Manage wallets" SHALL get "Refund to wallet" on cancelled bookings marked "paid" (see wallets, "Refund of items paid by hand"), with confirmation.

#### Scenario: Pay from the details page
- **GIVEN** "jdoe" has a booking with total 12.00 that is "not paid" and the wallet has balance 20.00
- **WHEN** "jdoe" opens the booking's details page and selects "Pay from wallet"
- **THEN** the details page shows "paid via wallet"
