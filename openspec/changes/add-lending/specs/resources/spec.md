# Spec Delta

## MODIFIED Requirements

### Requirement: Resource data
A resource SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively), an optional description (at most 2000 characters), a kind (single resource, set or member, see "Sets and members"), a price (≥ 0, at most 2 decimals) with the price unit "per hour", "per day" or "per week", a slot length and an optional minimum booking duration. Price, slot length and minimum duration SHALL come from the group unless overridden (see "Settings from the group").

#### Scenario: Create a resource
- **WHEN** an authorized user saves "Laser cutter" with price 5.00, slot length 30 minutes and default schedule "Lab"
- **THEN** the resource "Laser cutter" exists with these values

#### Scenario: Price per day
- **WHEN** an authorized user saves "Sewing machine" with price 20.00 per day
- **THEN** the resource "Sewing machine" has the price 20.00 per day

#### Scenario: Price unit by default
- **WHEN** an authorized user saves "Sewing machine" with price 2.00 and no price unit
- **THEN** the resource "Sewing machine" has the price 2.00 per hour

#### Scenario: Price from the group
- **GIVEN** group "Sewing" with price 3.00 per hour
- **WHEN** an authorized user saves "Sewing machine" in "Sewing" without overriding the price
- **THEN** the resource "Sewing machine" has the price 3.00 per hour

#### Scenario: Duplicate name
- **GIVEN** a resource "Laser cutter"
- **WHEN** a resource " laser CUTTER " is saved
- **THEN** the save is rejected with the message that the name is already used

#### Scenario: Negative price
- **WHEN** a resource is saved with price per hour -1
- **THEN** the save is rejected with a message at the price

#### Scenario: Price per week
- **WHEN** an authorized user saves "Camera" with price 40.00 per week
- **THEN** the resource "Camera" has the price 40.00 per week

### Requirement: Settings from the group
A resource SHALL use each group default (see resource-groups, "Group booking defaults") unless it overrides it. Overrides SHALL exist for: price with unit, slot length, minimum duration, end rule, cancellation deadline, booking horizon, buffers (before and after together), booking access, opening hours (default and role schedules together), lending (lendable and late fee together). An override SHALL replace the group's value; nothing SHALL be merged.

#### Scenario: Access from the group
- **GIVEN** group "Laser cutting" is restricted to role "Laser" and "Laser cutter" in that group does not override the access
- **WHEN** access is checked for a user without "Laser"
- **THEN** the result is "no permission for this resource"

#### Scenario: Override the access
- **GIVEN** group "Laser cutting" is restricted to role "Laser" and "Laser cutter" in that group overrides the access with all signed-in users
- **WHEN** access is checked for any signed-in user
- **THEN** the user may book it

#### Scenario: Override the opening hours
- **GIVEN** group "3D printing" with default schedule "Lab" and role schedule "Staff" → "Building"; "Prusa MK4" overrides the opening hours with default schedule "Workshop" and no role schedule
- **WHEN** the applicable schedules of "Prusa MK4" for a holder of "Staff" are determined
- **THEN** it is only "Workshop"

#### Scenario: Override the booking horizon with no limit
- **GIVEN** group "Laser cutting" with booking horizon 10080 minutes and "Laser cutter" in that group overrides the booking horizon with an empty value
- **WHEN** the booking horizon of "Laser cutter" is determined
- **THEN** "Laser cutter" has no booking horizon

#### Scenario: Lendable from the group
- **GIVEN** group "Cameras" is lendable and "Camera" in that group does not override the lending settings
- **WHEN** "jdoe" books "Camera"
- **THEN** the booking is a loan

## ADDED Requirements

### Requirement: Price per week of a booking
Besides the prices per hour and per day (see "Prices per hour and per day of a booking"), the system SHALL return the price per week, summed the same way from the base price and the selected values with unit "per week"; it SHALL be 0 if negative.

#### Scenario: Week price without value
- **GIVEN** "Camera" with price 40.00 per week
- **WHEN** the price per week without option values is requested
- **THEN** it is 40.00
