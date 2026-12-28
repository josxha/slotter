## MODIFIED Requirements

### Requirement: Delete dialog
Deleting an account SHALL require confirming a dialog that names the account, states that deletion cannot be undone and shows the wallet balance if it is above 0 ("The wallet balance of <amount> will be lost") and offers the choice "Keep bookings and registrations anonymized" (default) or "Delete bookings and registrations". The own account SHALL offer no delete action.

#### Scenario: Confirmed deletion
- **WHEN** the user deletes "ben", keeps the default and confirms
- **THEN** "ben" disappears from the list and a success message is shown

#### Scenario: Cancelled deletion
- **WHEN** the user cancels the dialog
- **THEN** "ben" still exists

#### Scenario: Account with wallet balance
- **GIVEN** the wallet of "ben" has balance 15.00
- **WHEN** the user deletes "ben"
- **THEN** the dialog says that the wallet balance of 15.00 will be lost
