# materials Specification

## Purpose

Materials that are sold or used internally: data, price, stock, deliveries, write-offs and stock history.

## Requirements

### Requirement: Permission to manage materials
The permission catalog SHALL contain "Manage materials". Creating, changing and deleting materials and recording deliveries SHALL require it and SHALL be rejected otherwise.

#### Scenario: Create without permission
- **GIVEN** "jdoe" holds every permission but not "Manage materials"
- **WHEN** "jdoe" creates the material "Acrylic glass 3 mm"
- **THEN** the change is rejected and the material does not exist

### Requirement: Material data
A material SHALL have a unique name (case-insensitive, 1–100 characters), a type (1–50 characters, e.g. "Acrylic glass"), a unit (piece, sheet, m, m², kg, g, l or ml), a price per unit (0 or more, 2 decimals), an optional description (up to 1000 characters) and whether it is offered. An opening stock MAY be given on creation. The unit SHALL NOT change after creation.

#### Scenario: Create a material
- **WHEN** an administrator creates the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **THEN** the stock of "Acrylic glass 3 mm" is 20

#### Scenario: Duplicate name
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** an administrator creates the material "ACRYLIC GLASS 3 MM" with 5 sheets at 1.00
- **THEN** the change is rejected with "This name is already in use"

### Requirement: Quantities
Quantities SHALL be whole numbers for pieces and sheets and SHALL have up to 3 decimals for other units. A quantity that is sold, written off or delivered SHALL be greater than 0.

#### Scenario: Part of a sheet
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** "assistant" writes off 0.5 of "Acrylic glass 3 mm" with reason "Broken"
- **THEN** the change is rejected with "Enter a whole number"

### Requirement: Materials visible to signed-in users
All signed-in users SHALL see offered materials with name, type, price and stock. Materials that are not offered SHALL be visible only to users with "Manage materials", "Sell materials" or "Take inventory".

#### Scenario: Not offered
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **AND** the material "Finnboard 2 mm" is not offered
- **WHEN** "jdoe", who holds no permission, lists the materials
- **THEN** the list contains only "Acrylic glass 3 mm"

### Requirement: Stock never negative
A change that would make the stock of a material negative SHALL be rejected with the available quantity, and nothing SHALL change.

#### Scenario: Write off more than in stock
- **GIVEN** the material "Acrylic glass 3 mm" with 3 sheets at 8.50
- **WHEN** "assistant" writes off 5 of "Acrylic glass 3 mm" with reason "Broken"
- **THEN** the change is rejected with "Only 3 sheets in stock"
- **AND** the stock of "Acrylic glass 3 mm" is 3

### Requirement: Stock history
Every stock change SHALL be kept with time, kind (opening stock, delivery, sale, internal use, cancellation, write-off, stocktaking), quantity, resulting stock, acting user and reason or note. Users with "Manage materials" or "Sell materials" SHALL see it.

#### Scenario: History of a material
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** an administrator records a delivery of 10 of "Acrylic glass 3 mm"
- **AND** "assistant" writes off 2 of "Acrylic glass 3 mm" with reason "Broken"
- **THEN** the history of "Acrylic glass 3 mm" is "write-off -2 = 28, delivery +10 = 30, opening stock +20 = 20"

### Requirement: Write-offs
Users with "Sell materials" SHALL write off quantities for loss, breakage or waste. A reason (1–200 characters) SHALL be required.

#### Scenario: Reason missing
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** "assistant" writes off 2 of "Acrylic glass 3 mm" without a reason
- **THEN** the change is rejected with "Enter a reason"

### Requirement: Delete a material
A material SHALL be deletable only while it was never sold, used internally, written off or counted. Otherwise deleting SHALL be rejected with the advice to stop offering it.

#### Scenario: Unused material
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** an administrator deletes the material "Acrylic glass 3 mm"
- **THEN** the material does not exist

#### Scenario: Sold material
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **AND** "assistant" sold 1 of "Acrylic glass 3 mm"
- **WHEN** an administrator deletes the material "Acrylic glass 3 mm"
- **THEN** the change is rejected with "can no longer be deleted"

### Requirement: Material events
Creating, changing and deleting a material, deliveries and write-offs SHALL be recorded in the event log with the acting user and the material; deliveries and write-offs also with quantity and reason.

#### Scenario: Write-off recorded
- **GIVEN** the material "Acrylic glass 3 mm" with 20 sheets at 8.50
- **WHEN** "assistant" writes off 2 of "Acrylic glass 3 mm" with reason "Broken"
- **THEN** the event log contains "written off" naming "assistant", "Acrylic glass 3 mm" and "Broken"
