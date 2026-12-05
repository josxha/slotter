## MODIFIED Requirements

### Requirement: Price per hour of a booking
For a resource and the selected option values (at most one per assigned option), the system SHALL return the price per hour: the resource price, replaced by the price of a selected value with mode "replaces", plus the prices of all selected values with mode "adds", and 0 if this sum is negative.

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
