# wallets-ui Specification

## Purpose

Pages to view the own wallet and, for staff, to find, view, credit and debit wallets of all users.

## Requirements

### Requirement: Wallet navigation entries
The navigation SHALL show "Wallet" among the daily entries to users whose wallet has at least one transaction, and "Wallets" under the heading "Wallets" to holders of "Manage wallets".

#### Scenario: User without transactions
- **GIVEN** "ben" holds no permission and the wallet of "ben" has no transactions
- **WHEN** "ben" opens `/`
- **THEN** the navigation has no "Wallet" entry

#### Scenario: User with a refund
- **GIVEN** "jdoe" holds no permission and the wallet of "jdoe" has a refund
- **WHEN** "jdoe" opens `/`
- **THEN** the navigation has a "Wallet" entry

### Requirement: Own wallet page
`/wallet` SHALL show the signed-in user's balance and transactions, newest first, each with time, kind, amount, reason and a link to the booking or event. It SHALL need sign-in.

#### Scenario: Transactions listed
- **GIVEN** the wallet of "jdoe" has a credit of 50.00 and a payment of 12.00
- **WHEN** "jdoe" opens `/wallet`
- **THEN** the page shows balance 38.00 and both transactions

### Requirement: Wallet list for staff
`/wallets` SHALL list users with a balance other than 0 with name, email and balance, sorted by name; a text search over all active users SHALL find any user by name or email. It SHALL need "Manage wallets".

#### Scenario: Without permission
- **GIVEN** a user who holds every permission but not "Manage wallets"
- **WHEN** the user opens `/wallets`
- **THEN** the access denied page is shown

### Requirement: Wallet page for staff
`/wallets/{user}` SHALL show the user's balance and transactions with the acting user, and offer "Credit" and "Debit" with amount and reason. It SHALL need "Manage wallets".

#### Scenario: Credit from the wallet page
- **GIVEN** "office" holds "Manage wallets" and the wallet of "jdoe" has balance 0.00
- **WHEN** "office" opens the wallet page of "jdoe"
- **AND** "office" selects "Credit", enters 50.00 and reason "Cash top-up" and saves
- **THEN** the page shows balance 50.00 and the transaction "Cash top-up"

#### Scenario: Someone else's wallet
- **GIVEN** "ben" holds no permission
- **WHEN** "ben" opens the wallet page of "jdoe"
- **THEN** the access denied page is shown
