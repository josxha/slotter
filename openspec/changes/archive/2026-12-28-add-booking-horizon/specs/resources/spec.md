## ADDED Requirements

### Requirement: Booking horizon
A resource SHALL have an optional booking horizon in minutes (1–525600): how far ahead of the current time a booking may start. It SHALL come from its group unless overridden. An empty horizon SHALL mean no limit.

#### Scenario: Horizon from the group
- **GIVEN** group "Laser cutting" with booking horizon 10080 minutes
- **WHEN** an authorized user creates a resource in "Laser cutting" without changing the horizon
- **THEN** the resource has the booking horizon 10080 minutes

#### Scenario: Invalid horizon
- **WHEN** a resource is saved with booking horizon 0
- **THEN** the save is rejected with a message at the booking horizon

## MODIFIED Requirements

### Requirement: Settings from the group
A resource SHALL use each group default (see resource-groups, "Group booking defaults") unless it overrides it. Overrides SHALL exist for: price with unit, slot length, minimum duration, end rule, cancellation deadline, booking horizon, buffers (before and after together), booking access, opening hours (default and role schedules together). An override SHALL replace the group's value; nothing SHALL be merged.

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
