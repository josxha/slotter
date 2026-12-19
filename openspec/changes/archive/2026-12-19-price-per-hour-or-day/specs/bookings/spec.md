## MODIFIED Requirements

### Requirement: Price of a booking
For the booked resource the system SHALL store the price per hour and the price per day (resource rules: resource price and selected values) and the name, price and price unit of each selected value at the time of booking. The total SHALL be the price per hour times the duration in hours plus the price per day times the duration in days (1 day = 24 hours), rounded to 2 decimals. Later price changes SHALL NOT change stored bookings.

#### Scenario: Price with material
- **GIVEN** "Prusa MK4" with price 1.00 and "PLA" 0.50 (adds)
- **WHEN** "jdoe" books it with "PLA" for 90 minutes
- **THEN** the booking shows 1.50 per hour and 2.25 in total

#### Scenario: Price changed later
- **GIVEN** the same booking
- **WHEN** an administrator changes the price of "PLA" to 0.80
- **THEN** the booking still shows 2.25

#### Scenario: Price per day
- **GIVEN** "Sewing machine" with price 20.00 per day
- **WHEN** "jdoe" books it for 36 hours
- **THEN** the booking shows 20.00 per day and 30.00 in total

#### Scenario: Prices per hour and per day
- **GIVEN** "Sewing machine" with price 20.00 per day and "Thread" 0.50 per hour (adds)
- **WHEN** "jdoe" books it with "Thread" for 12 hours
- **THEN** the booking shows 0.50 per hour, 20.00 per day and 16.00 in total

#### Scenario: Price unit changed later
- **GIVEN** "jdoe" booked "Sewing machine" with price 20.00 per day for 24 hours
- **WHEN** an administrator changes the price of "Sewing machine" to 2.00 per hour
- **THEN** the booking still shows 20.00
