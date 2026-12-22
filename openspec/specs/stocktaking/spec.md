# stocktaking Specification

## Purpose

Counting materials and correcting their stock while sales continue.

## Requirements

### Requirement: Permission to take inventory
The permission catalog SHALL contain "Take inventory". Starting, counting, completing, discarding and viewing a stocktaking SHALL require it and SHALL be rejected otherwise.

#### Scenario: Start without permission
- **GIVEN** "jdoe" holds every permission but not "Take inventory"
- **WHEN** "jdoe" starts a stocktaking
- **THEN** it is rejected and no stocktaking exists

### Requirement: Start a stocktaking
A stocktaking SHALL list all materials that exist when it starts, also those not offered. Only one stocktaking SHALL be open at a time.

#### Scenario: Second stocktaking
- **GIVEN** an open stocktaking of "Acrylic glass 3 mm" with 20 sheets
- **WHEN** an administrator starts a stocktaking
- **THEN** it is rejected with "already open"

### Requirement: Count materials
Per material the counted quantity (0 or more) SHALL be entered, changed or removed while the stocktaking is open. The difference SHALL be the counted quantity minus the stock at the time of counting. Counting SHALL NOT change the stock.

#### Scenario: Count does not change the stock
- **GIVEN** an open stocktaking of "Acrylic glass 3 mm" with 20 sheets
- **WHEN** an administrator counts 18 of "Acrylic glass 3 mm"
- **THEN** the difference of "Acrylic glass 3 mm" is -2
- **AND** the stock of "Acrylic glass 3 mm" is 20

### Requirement: Complete a stocktaking
Completing SHALL add each difference to the current stock, so changes after counting stay included. Materials without a count SHALL stay unchanged. At least one material SHALL be counted. If a stock would become negative, completing SHALL be rejected with the name of the material to count again, and the count of that material SHALL be removed. A completed stocktaking SHALL NOT change and SHALL stay viewable.

#### Scenario: Stock corrected
- **GIVEN** an open stocktaking of "Acrylic glass 3 mm" with 20 sheets
- **WHEN** an administrator counts 18 of "Acrylic glass 3 mm"
- **AND** an administrator completes the stocktaking
- **THEN** the stock of "Acrylic glass 3 mm" is 18

#### Scenario: Sale after counting
- **GIVEN** an open stocktaking of "Acrylic glass 3 mm" with 20 sheets
- **WHEN** an administrator counts 18 of "Acrylic glass 3 mm"
- **AND** "assistant" sells 3 of "Acrylic glass 3 mm"
- **AND** an administrator completes the stocktaking
- **THEN** the stock of "Acrylic glass 3 mm" is 15

#### Scenario: Nothing counted
- **GIVEN** an open stocktaking of "Acrylic glass 3 mm" with 20 sheets
- **WHEN** an administrator completes the stocktaking
- **THEN** it is rejected with "Count at least one material"

#### Scenario: More sold than counted
- **GIVEN** an open stocktaking of "Acrylic glass 3 mm" with 20 sheets
- **WHEN** an administrator counts 2 of "Acrylic glass 3 mm"
- **AND** "assistant" sells 5 of "Acrylic glass 3 mm"
- **AND** an administrator completes the stocktaking
- **THEN** it is rejected with "Count Acrylic glass 3 mm again"
- **AND** the stock of "Acrylic glass 3 mm" is 15
- **AND** "Acrylic glass 3 mm" is not counted

### Requirement: Discard a stocktaking
An open stocktaking SHALL be discardable. Its counts SHALL be deleted and the stock SHALL stay unchanged.

#### Scenario: Discarded
- **GIVEN** an open stocktaking of "Acrylic glass 3 mm" with 20 sheets
- **WHEN** an administrator counts 18 of "Acrylic glass 3 mm"
- **AND** an administrator discards the stocktaking
- **THEN** no stocktaking exists
- **AND** the stock of "Acrylic glass 3 mm" is 20

### Requirement: Stocktaking events
Starting, completing and discarding a stocktaking SHALL be recorded in the event log with the acting user; completing also with the number of corrected materials.

#### Scenario: Completion recorded
- **GIVEN** an open stocktaking of "Acrylic glass 3 mm" with 20 sheets
- **WHEN** an administrator counts 18 of "Acrylic glass 3 mm"
- **AND** an administrator completes the stocktaking
- **THEN** the event log contains "stocktaking completed" with 1 corrected material
