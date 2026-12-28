## MODIFIED Requirements

### Requirement: Payment status on booking pages
The details page and the views "My bookings" and "All bookings" SHALL show the payment status, with the budget for "paid via <budget>" and the open amount for "not paid". The details page SHALL list the payments with source and amount and offer "Mark as paid" (with "Payment details") or "Mark as not paid" to holders of "Book for others" for bookings not charged to a budget. "All bookings" SHALL filter by: all, paid, not paid, paid via a budget, paid from the wallet.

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

#### Scenario: Open amount after the wallet
- **GIVEN** "desk" holds "View bookings"; one booking with total 12.00 has 8.00 from the wallet and one is paid
- **WHEN** "desk" filters "All bookings" by "not paid"
- **THEN** only the first booking is listed with 4.00 open

### Requirement: Payment choice on the booking page
If the total is above 0 and the user the booking is for may charge at least one budget for its time, the details step SHALL ask for the required "Payment", without a preselected choice: "Manual" (paid outside Slotter) or one of these budgets with its remaining amount. With a budget chosen, it SHALL ask for "Purpose" (see budgets, "Purpose of a charge"). Without such a budget the payment is manual without asking. "Use wallet balance" applies to manual payment only (see "Use wallet balance").

#### Scenario: Charge a booking
- **GIVEN** "jdoe" is a member of "Drone prototype" with 400.00 remaining and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" chooses "Drone prototype" in "Payment", enters the purpose "Print prototype" and saves
- **THEN** the details page of the booking shows "paid via Drone prototype" and "Print prototype"

#### Scenario: Pay yourself
- **GIVEN** "jdoe" is a member of "Drone prototype"
- **WHEN** "jdoe" chooses "Manual" in "Payment" for a booking with total 12.00 and saves
- **THEN** the details page of the booking shows "not paid"

#### Scenario: No budget available
- **GIVEN** "anna" belongs to no budget
- **WHEN** "anna" reaches the details step of a booking with total 12.00
- **THEN** no "Payment" field is shown

### Requirement: Budget in the staff edit form
`/bookings/{id}/edit` SHALL offer "Payment" ("Manual" and the budgets the booking's user may charge for its time, plus the current budget), "Purpose" and "Use wallet balance" with the balance of the booking's user, so that staff can set, change or remove the charge or the payment from the wallet. The live check SHALL include the budget.

#### Scenario: Remove a charge
- **GIVEN** a booking of "jdoe" charged to "Drone prototype"
- **WHEN** "assistant" chooses "Manual" in "Payment" in the edit form and saves
- **THEN** the booking is no longer charged and shows "not paid"

## ADDED Requirements

### Requirement: Use wallet balance
If the total is above 0, the payment is manual and the wallet balance of the user the booking is for is above 0, the details step SHALL offer "Use wallet balance (<balance>)", off by default. When on, it SHALL show the amount paid from the wallet and the rest left for manual payment, e.g. "8.00 from wallet, 4.00 to pay". With a budget chosen it SHALL NOT be shown.

#### Scenario: Wallet covers the total
- **GIVEN** "jdoe" belongs to no budget, the wallet of "jdoe" has balance 20.00 and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" turns on "Use wallet balance" and saves
- **THEN** the details page of the booking shows "paid" and a payment of 12.00 from the wallet

#### Scenario: Balance below the total
- **GIVEN** the wallet of "jdoe" has balance 8.00
- **WHEN** "jdoe" turns on "Use wallet balance" for a booking with total 12.00
- **THEN** the details step shows "8.00 from wallet, 4.00 to pay"

#### Scenario: Not with a budget
- **GIVEN** "jdoe" is a member of "Drone prototype" and the wallet of "jdoe" has balance 20.00
- **WHEN** "jdoe" chooses "Drone prototype" in "Payment"
- **THEN** "Use wallet balance" is not shown

### Requirement: Pay a booking later from the wallet
The details page of a booking that is not cancelled, "not paid" and not charged to a budget SHALL offer "Pay from wallet" with the amount it pays to the user it is for, if the wallet balance is above 0. Holders of "Manage wallets" SHALL get "Refund to wallet" on cancelled bookings with manual payments (see wallets, "Refund of manual payments"), with confirmation.

#### Scenario: Pay from the details page
- **GIVEN** "jdoe" has a booking with total 12.00 that is "not paid" and the wallet has balance 20.00
- **WHEN** "jdoe" opens the booking's details page and selects "Pay from wallet"
- **THEN** the details page shows "paid" and a payment of 12.00 from the wallet
