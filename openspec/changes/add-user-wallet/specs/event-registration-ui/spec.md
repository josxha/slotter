## MODIFIED Requirements

### Requirement: Payment choice when registering
If the event's fee is above 0 and the user may charge a budget for the event's period or has a wallet balance above 0, the event page SHALL ask for "Payment" (and "Purpose" for a budget) when registering or joining the waiting list, like the booking page (see booking-ui, "Payment choice on the booking page"). It SHALL show the payment status of the user's own registration, "reserved" for a budget while waiting.

#### Scenario: Register on a budget
- **GIVEN** "jdoe" is a member of "Drone prototype" and "Laser cutter introduction" has fee 20.00 and free places
- **WHEN** "jdoe" chooses "Drone prototype" in "Payment", enters the purpose "Training for the prototype" and selects "Register"
- **THEN** "jdoe" is shown as registered with "paid via Drone prototype"

#### Scenario: Register via wallet with too little balance
- **GIVEN** the wallet of "jdoe" has balance 15.00 and "Laser cutter introduction" has fee 20.00 and free places
- **WHEN** "jdoe" chooses "Wallet" in "Payment" and selects "Register"
- **THEN** "jdoe" is shown as registered with "partly paid" and 5.00 open

## ADDED Requirements

### Requirement: Pay a registration later from the wallet
The event page SHALL offer "Pay from wallet" to a registered participant whose fee is not fully paid, if the wallet balance is above 0. The participant list SHALL show payments with source and amount, offer "Mark as paid" with "Payment details", and offer "Refund to wallet" to holders of "Manage wallets" for cancelled registrations with manual payments, with confirmation.

#### Scenario: Pay the fee from the event page
- **GIVEN** "jdoe" is registered for a workshop with fee 20.00 that is "not paid" and the wallet has balance 25.00
- **WHEN** "jdoe" opens the event and selects "Pay from wallet"
- **THEN** "jdoe" is shown as registered with "paid"
