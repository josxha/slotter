# material-sales Specification

## Purpose

Sales and internal use of materials: prices, buyer, purpose, cancellation, own purchases and revenue.

## Requirements

### Requirement: Permission to sell materials
The permission catalog SHALL contain "Sell materials". Selling, recording internal use, cancelling, writing off (see materials) and listing all sales SHALL require it and SHALL be rejected otherwise.

#### Scenario: Sell without permission
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **AND** "jdoe" holds every permission but not "Sell materials"
- **WHEN** "jdoe" sells 1 of "Acrylic glass 3 mm"
- **THEN** the sale is rejected and the stock of "Acrylic glass 3 mm" is 20

### Requirement: Sell materials
A sale SHALL hold one or more offered materials, each once with a quantity, the seller and the time. It SHALL reduce the stock of all its materials or, if one of them is rejected, of none.

#### Scenario: Several materials
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **AND** the material "Finnboard 2 mm" with 50 sheets at 2.00
- **WHEN** "assistant" sells 2 of "Acrylic glass 3 mm" and 3 of "Finnboard 2 mm"
- **THEN** the total of the sale is 23.00
- **AND** the stock of "Acrylic glass 3 mm" is 18
- **AND** the stock of "Finnboard 2 mm" is 47

#### Scenario: One material short
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **AND** the material "Finnboard 2 mm" with 1 sheet at 2.00
- **WHEN** "assistant" sells 2 of "Acrylic glass 3 mm" and 3 of "Finnboard 2 mm"
- **THEN** the sale is rejected with "Only 1 sheet in stock"
- **AND** the stock of "Acrylic glass 3 mm" is 20

### Requirement: Price of a sale
A sale SHALL use the prices at the time of the sale. If a price is no longer the one shown to the seller, the sale SHALL be rejected, and the selling page SHALL show the new price. Each material's amount SHALL be rounded to 2 decimals. Later changes of price or name SHALL NOT change it. A sale SHALL count as paid when it is recorded.

#### Scenario: Price changed later
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **AND** "assistant" sold 2 of "Acrylic glass 3 mm"
- **WHEN** an administrator changes the price of "Acrylic glass 3 mm" to 10.00
- **THEN** the total of the sale is 17.00

#### Scenario: Price changed before recording
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** an administrator changes the price of "Acrylic glass 3 mm" to 10.00
- **AND** "assistant" sells 2 of "Acrylic glass 3 mm" at the shown price 8.50
- **THEN** the sale is rejected with "price has changed"
- **AND** the stock of "Acrylic glass 3 mm" is 20

### Requirement: Buyer
A sale MAY name an active account as buyer. Users SHALL see their own purchases with materials, quantities, total and whether they were cancelled, and no purchases of others.

#### Scenario: Own purchases
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** "assistant" sells 2 of "Acrylic glass 3 mm" to "jdoe"
- **AND** "assistant" sells 1 of "Acrylic glass 3 mm" to "anna"
- **THEN** the purchases of "jdoe" are "2 Acrylic glass 3 mm"

### Requirement: Internal use
Instead of a sale, users with "Sell materials" SHALL record internal use of one or more materials. It SHALL reduce the stock like a sale, have a total of 0 and no buyer, and MAY have a purpose (up to 200 characters). The user who took the material SHALL be stored. The stock history SHALL show it as internal use.

#### Scenario: Material for a workshop
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** "assistant" takes 4 of "Acrylic glass 3 mm" for internal use with purpose "Workshop"
- **THEN** the total of the sale is 0.00
- **AND** the stock of "Acrylic glass 3 mm" is 16
- **AND** the history of "Acrylic glass 3 mm" is "internal use -4 = 16, opening stock +20 = 20"

### Requirement: Cancel a sale
Users with "Sell materials" SHALL cancel a sale or internal use as a whole, once. Cancelling SHALL return the quantities to the stock. The cancelled sale SHALL stay listed with the time and the cancelling user.

#### Scenario: Sale cancelled
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **AND** "assistant" sold 2 of "Acrylic glass 3 mm"
- **WHEN** "assistant" cancels the sale
- **THEN** the stock of "Acrylic glass 3 mm" is 20

#### Scenario: Cancelled twice
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **AND** "assistant" sold 2 of "Acrylic glass 3 mm"
- **WHEN** "assistant" cancels the sale
- **AND** "assistant" cancels the sale
- **THEN** the sale is rejected with "already cancelled"
- **AND** the stock of "Acrylic glass 3 mm" is 20

### Requirement: Revenue and value of internal use
For the sales in a period the system SHALL report the revenue (total of the sales) and, separately, the value of internal use at the prices of that time. Cancelled ones SHALL NOT count.

#### Scenario: Separate sums
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** "assistant" sells 2 of "Acrylic glass 3 mm"
- **AND** "assistant" takes 4 of "Acrylic glass 3 mm" for internal use with purpose "Workshop"
- **THEN** the revenue is 17.00 and the value of internal use is 34.00

### Requirement: Sales of deleted accounts
When an account is deleted, its purchases SHALL stay without buyer, also if owned data is deleted, because revenue and stock depend on them. Where the account sold, cancelled or used material, "deleted user" SHALL be shown; the purpose of its internal use SHALL be removed.

#### Scenario: Buyer deleted
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **AND** "assistant" sold 2 of "Acrylic glass 3 mm" to "jdoe"
- **WHEN** an administrator deletes "jdoe" with owned data
- **THEN** the sale has no buyer and its total is 17.00

### Requirement: Sale events
Sales, internal use and cancellations SHALL be recorded in the event log with the acting user, materials and quantities; sales with the total. Buyer and purpose SHALL NOT be recorded there.

#### Scenario: Sale recorded
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** "assistant" sells 2 of "Acrylic glass 3 mm" to "jdoe"
- **THEN** the event log contains "sold" naming "assistant" and "Acrylic glass 3 mm" but not "jdoe"
