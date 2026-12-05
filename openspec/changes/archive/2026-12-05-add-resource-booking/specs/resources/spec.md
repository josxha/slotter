# Spec Delta

## MODIFIED Requirements

### Requirement: Delete a resource
An authorized user SHALL delete a resource after confirmation. Deleting SHALL remove its option assignments, booking roles, role schedules and its bookings (see bookings). Options and their values SHALL remain.

#### Scenario: Delete resource
- **GIVEN** "Old printer" uses option "Material"
- **WHEN** an authorized user deletes it and confirms
- **THEN** "Old printer" no longer exists and "Material" still exists

#### Scenario: Delete a booked resource
- **GIVEN** "Old printer" has two bookings
- **WHEN** an authorized user deletes it and confirms
- **THEN** both bookings no longer exist

## ADDED Requirements

### Requirement: Cancellation deadline
A resource SHALL have an optional cancellation deadline in minutes (0–525600) before the start until which users may cancel their own bookings. New resources SHALL default to 1440. An empty deadline SHALL mean that users cannot cancel their own bookings of this resource.

#### Scenario: Default for new resources
- **WHEN** an authorized user creates a resource without changing the deadline
- **THEN** the resource has the cancellation deadline 1440 minutes

#### Scenario: Deadline out of range
- **WHEN** a resource is saved with cancellation deadline -5
- **THEN** the save is rejected with a message at the deadline
