# material-shop-ui Specification

## Purpose

The pages of the material shop: materials with stock, material form, stock history, selling, sales, own purchases and stocktaking, with navigation entries and localization.

## Requirements

### Requirement: Materials page
Page `/materials` SHALL show all signed-in users the materials with name, type, price per unit and stock, with a search over name and type. Materials without stock SHALL be marked "Out of stock". The page SHALL link to the own purchases. Functions to create, change and delete SHALL be shown only with "Manage materials".

#### Scenario: Stock for everyone
- **GIVEN** the materials "Acrylic glass 3 mm" with 20 sheets and "Finnboard 2 mm" with 0 sheets
- **AND** a user who holds no permission
- **WHEN** the user opens `/materials`
- **THEN** "Acrylic glass 3 mm" is listed with "20 sheets" and "Finnboard 2 mm" with "Out of stock"
- **AND** the "New material" button is not shown

#### Scenario: Search
- **GIVEN** the materials "Acrylic glass 3 mm" with 20 sheets and "Finnboard 2 mm" with 50 sheets
- **WHEN** an authorized user opens `/materials`
- **AND** the user searches the materials for "finn"
- **THEN** only "Finnboard 2 mm" is listed

### Requirement: Material form
`/materials/new` and `/materials/{id}` SHALL offer the material data to users with "Manage materials"; the opening stock only for a new material, the unit only there changeable. Messages SHALL appear at the fields. Saving SHALL show `/materials` with a success message.

#### Scenario: New material
- **WHEN** an authorized user opens `/materials/new`
- **AND** the user saves the material "Finnboard 2 mm" of type "Board" with price 2.00 and opening stock 50
- **THEN** "Finnboard 2 mm" is listed with "50 pieces"

#### Scenario: Form without permission
- **GIVEN** a user who holds every permission but not "Manage materials"
- **WHEN** the user opens `/materials/new`
- **THEN** the access denied page is shown

### Requirement: Stock page
`/materials/{id}/stock` SHALL show stock and history, newest first, to users with "Manage materials" or "Sell materials". It SHALL offer recording a delivery with "Manage materials" and writing off with "Sell materials".

#### Scenario: Write off on the page
- **GIVEN** the materials "Acrylic glass 3 mm" with 20 sheets and "Finnboard 2 mm" with 50 sheets
- **WHEN** an authorized user opens the stock page of "Acrylic glass 3 mm"
- **AND** the user writes off 2 with reason "Broken"
- **THEN** the history shows a write-off of 2 with "Broken" and the stock "18 sheets"

### Requirement: Selling page
`/materials/sell` SHALL offer users with "Sell materials" the choice between sale (default) and internal use, rows with material and quantity, the total and, for a sale, an optional buyer (search by name, user name or email); for internal use an optional purpose instead of the buyer. After recording it SHALL show a success message and an empty form. Messages about a material SHALL appear at its row.

#### Scenario: Sell on the page
- **GIVEN** the materials "Acrylic glass 3 mm" with 20 sheets and "Finnboard 2 mm" with 50 sheets
- **WHEN** an authorized user opens `/materials/sell`
- **AND** the user enters 2 of "Acrylic glass 3 mm"
- **THEN** the total shown is 17.00
- **WHEN** the user records it
- **AND** the user opens `/materials`
- **THEN** "Acrylic glass 3 mm" is listed with "18 sheets"

#### Scenario: Internal use on the page
- **GIVEN** the materials "Acrylic glass 3 mm" with 20 sheets and "Finnboard 2 mm" with 50 sheets
- **WHEN** an authorized user opens `/materials/sell`
- **AND** the user chooses "Internal use"
- **THEN** the page shows the field "Purpose" and not the field "Buyer"

#### Scenario: Not enough stock
- **GIVEN** the materials "Acrylic glass 3 mm" with 1 sheet and "Finnboard 2 mm" with 50 sheets
- **WHEN** an authorized user opens `/materials/sell`
- **AND** the user enters 2 of "Acrylic glass 3 mm"
- **AND** the user records it
- **THEN** the row shows "Only 1 sheet in stock"

### Requirement: Sales page
`/materials/sales` SHALL list sales and internal use, newest first, for users with "Sell materials", with time, materials, buyer or purpose, seller and total, and mark internal use and cancelled ones. Filters: period (default the last 30 days), kind and "show cancelled" (default off). It SHALL show revenue and value of internal use for the period separately. Cancelling SHALL need a confirmation.

#### Scenario: Internal use marked
- **GIVEN** a sale of 2 and an internal use of 4 of "Acrylic glass 3 mm" at 8.50
- **WHEN** an authorized user opens `/materials/sales`
- **THEN** the page shows the revenue 17.00 and the value of internal use 34.00
- **AND** one of 2 listed entries is marked "Internal use"

#### Scenario: Cancel on the page
- **GIVEN** a sale of 2 and an internal use of 4 of "Acrylic glass 3 mm" at 8.50
- **WHEN** an authorized user opens `/materials/sales`
- **AND** the user cancels the sale and confirms
- **THEN** the page shows the revenue 0.00 and the value of internal use 34.00

### Requirement: Own purchases page
`/materials/purchases` SHALL list the signed-in user's own purchases, newest first.

#### Scenario: Own purchases listed
- **GIVEN** "assistant" sold 2 of "Acrylic glass 3 mm" at 8.50 to "jdoe"
- **WHEN** "jdoe" opens `/materials/purchases`
- **THEN** the purchase of 2 of "Acrylic glass 3 mm" is listed with 17.00

### Requirement: Stocktaking pages
`/materials/stocktaking` SHALL list stocktakings and offer starting one to users with "Take inventory". `/materials/stocktaking/{id}` SHALL list its materials with stock, counted quantity and difference, the number counted, and offer completing and discarding, each with a confirmation. A completed one SHALL be shown read-only.

#### Scenario: Count and complete on the page
- **GIVEN** the materials "Acrylic glass 3 mm" with 20 sheets and "Finnboard 2 mm" with 50 sheets
- **WHEN** an authorized user opens `/materials/stocktaking`
- **AND** the user starts a stocktaking
- **AND** the user enters the count 18 for "Acrylic glass 3 mm"
- **THEN** the page shows the difference -2 for "Acrylic glass 3 mm"
- **WHEN** the user completes the stocktaking and confirms
- **AND** the user opens `/materials`
- **THEN** "Acrylic glass 3 mm" is listed with "18 sheets"

#### Scenario: Stocktaking without permission
- **GIVEN** a user who holds every permission but not "Take inventory"
- **WHEN** the user opens `/materials/stocktaking`
- **THEN** the access denied page is shown

### Requirement: Material navigation entries
The navigation SHALL show "Materials" as a daily entry to all signed-in users and "Sell materials" with "Sell materials". Under the heading "Materials" it SHALL show "Material sales" with "Sell materials" and "Stocktaking" with "Take inventory".

#### Scenario: Entries of a user
- **GIVEN** a user who holds no permission
- **WHEN** the user opens `/`
- **THEN** the navigation shows "Materials" and no category heading

#### Scenario: Entries for sellers
- **GIVEN** a user who holds only "Sell materials"
- **WHEN** the user opens `/`
- **THEN** the "Material sales" entry is shown under the heading "Materials"
- **AND** the navigation has no "Stocktaking" entry

### Requirement: Localized material pages
All texts of the pages SHALL be available in English and German. Names, types, reasons and purposes SHALL be shown as entered.

#### Scenario: German materials page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/materials`
- **THEN** all labels are German

#### Scenario: German selling page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/materials/sell`
- **THEN** all labels are German
