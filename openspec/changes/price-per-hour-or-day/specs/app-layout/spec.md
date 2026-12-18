## ADDED Requirements

### Requirement: Prices with unit
Prices of resources, option values and bookings SHALL be shown with their unit: the amount in the configured currency followed by "/ hour" or "/ day" (German "/ Stunde", "/ Tag"). A booking SHALL show its price per hour and its price per day joined by "+", leaving out a price of 0; if both are 0, it SHALL show the price per hour. Totals SHALL be shown without unit.

#### Scenario: Day price of a resource
- **GIVEN** "Sewing machine" with price 20.00 per day
- **WHEN** an authorized user opens `/resources`
- **THEN** the price of "Sewing machine" reads "20.00 € / day"

#### Scenario: German unit
- **GIVEN** "Sewing machine" with price 20.00 per day
- **AND** the UI language is German
- **WHEN** an authorized user opens `/resources`
- **THEN** the price of "Sewing machine" reads "20,00 € / Tag"

#### Scenario: Booking with prices per hour and per day
- **GIVEN** a booking of "Sewing machine" with 0.50 per hour and 20.00 per day
- **WHEN** the user opens the details page of the booking
- **THEN** the price reads "0.50 € / hour + 20.00 € / day"
