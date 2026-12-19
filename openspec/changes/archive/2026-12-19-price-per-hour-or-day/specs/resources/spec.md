## RENAMED Requirements

- FROM: `### Requirement: Price per hour of a booking`
- TO: `### Requirement: Prices per hour and per day of a booking`

## MODIFIED Requirements

### Requirement: Resource data
A resource SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively), an optional description (at most 2000 characters), a price (≥ 0, at most 2 decimals, default 0) with the price unit "per hour" (default) or "per day", a number of instances (1–100, default 1), a slot length and an optional minimum booking duration.

#### Scenario: Create a resource
- **WHEN** an authorized user saves "Laser cutter" with price 5.00, 1 instance, slot length 30 minutes and default schedule "Lab"
- **THEN** the resource "Laser cutter" exists with these values

#### Scenario: Price per day
- **WHEN** an authorized user saves "Sewing machine" with price 20.00 per day
- **THEN** the resource "Sewing machine" has the price 20.00 per day

#### Scenario: Price unit by default
- **WHEN** an authorized user saves "Sewing machine" with price 2.00 and no price unit
- **THEN** the resource "Sewing machine" has the price 2.00 per hour

#### Scenario: Duplicate name
- **GIVEN** a resource "Laser cutter"
- **WHEN** a resource " laser CUTTER " is saved
- **THEN** the save is rejected with the message that the name is already used

#### Scenario: Negative price
- **WHEN** a resource is saved with price per hour -1
- **THEN** the save is rejected with a message at the price

### Requirement: Prices per hour and per day of a booking
For a resource and the selected option values (at most one per assigned option), the system SHALL return the price per hour and the price per day. The base price is the resource price, replaced by the price of a selected value with mode "replaces", with the unit of that price. The base price and the prices of all selected values with mode "adds" SHALL each add to the sum of their unit. Each sum SHALL be 0 if it is negative.

#### Scenario: No value
- **GIVEN** "3D printer" with price 1.00
- **WHEN** the price per hour without option values is requested
- **THEN** it is 1.00

#### Scenario: Material adds
- **GIVEN** "3D printer" with price 1.00 and "PLA" 0.50 (adds)
- **WHEN** the price per hour with "PLA" is requested
- **THEN** it is 1.50

#### Scenario: Material replaces
- **GIVEN** "3D printer" with price 1.00, "Resin" 3.00 (replaces) and "Support removal" 0.20 (adds)
- **WHEN** the price per hour with "Resin" and "Support removal" is requested
- **THEN** it is 3.20

#### Scenario: Discount
- **GIVEN** "3D printer" with price 1.00 and "Member" -0.30 (adds)
- **WHEN** the price per hour with "Member" is requested
- **THEN** it is 0.70

#### Scenario: Discount larger than the price
- **GIVEN** "3D printer" with price 1.00 and "Free" -2.00 (adds)
- **WHEN** the price per hour with "Free" is requested
- **THEN** it is 0.00

#### Scenario: Day price without value
- **GIVEN** "Sewing machine" with price 20.00 per day
- **WHEN** the price per day without option values is requested
- **THEN** it is 20.00

#### Scenario: Value replaces with another unit
- **GIVEN** "Sewing machine" with price 0.50 per hour and "Lending" 5.00 per day (replaces)
- **WHEN** the price per day with "Lending" is requested
- **THEN** it is 5.00

#### Scenario: No hourly price left after replacing
- **GIVEN** the same resource
- **WHEN** the price per hour with "Lending" is requested
- **THEN** it is 0.00

#### Scenario: Value adds in another unit
- **GIVEN** "Sewing machine" with price 20.00 per day and "Thread" 0.50 per hour (adds)
- **WHEN** the price per hour with "Thread" is requested
- **THEN** it is 0.50

#### Scenario: Discount only reduces its unit
- **GIVEN** "Sewing machine" with price 20.00 per day and "Member" -1.00 per hour (adds)
- **WHEN** the price per day with "Member" is requested
- **THEN** it is 20.00
