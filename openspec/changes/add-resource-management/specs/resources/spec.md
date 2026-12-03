# Spec Delta

## Purpose

Defines bookable resources, their materials and prices, who may book them, which opening hours apply, and the rule check that later booking use cases call.

## ADDED Requirements

### Requirement: Resource data
A resource SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively), an optional description (at most 2000 characters), a price per hour (≥ 0, at most 2 decimals, default 0), a number of instances (1–100, default 1), a slot length and an optional minimum booking duration.

#### Scenario: Create a resource
- **WHEN** an authorized user saves "Laser cutter" with price 5.00, 1 instance, slot length 30 minutes and default schedule "Lab"
- **THEN** the resource "Laser cutter" exists with these values

#### Scenario: Duplicate name
- **GIVEN** a resource "Laser cutter"
- **WHEN** a resource " laser CUTTER " is saved
- **THEN** the save is rejected with the message that the name is already used

#### Scenario: Negative price
- **WHEN** a resource is saved with price per hour -1
- **THEN** the save is rejected with a message at the price

### Requirement: Slot length and minimum duration
The slot length SHALL be between 5 and 240 minutes and divide 1440 without remainder. The minimum booking duration SHALL be empty (one slot) or a multiple of the slot length.

#### Scenario: Invalid slot length
- **WHEN** a resource is saved with slot length 25 minutes
- **THEN** the save is rejected because 25 does not divide 1440

#### Scenario: Minimum duration not a multiple
- **WHEN** a resource with slot length 30 minutes is saved with minimum duration 45 minutes
- **THEN** the save is rejected with a message at the minimum duration

### Requirement: Default schedule
Every resource SHALL reference exactly one opening hours schedule as its default schedule.

#### Scenario: Missing schedule
- **WHEN** a resource is saved without a default schedule
- **THEN** the save is rejected with a message at the schedule

### Requirement: Group schedules
A resource SHALL have zero or more group schedules, each a pair of a group and a schedule, at most one per group. For a user, the applicable schedules of a resource SHALL be its default schedule plus the group schedules of all groups the user is a member of.

#### Scenario: Group schedule applies to members
- **GIVEN** "Laser cutter" with default schedule "Lab" and group schedule "OIL team" → "Building"
- **WHEN** the applicable schedules for a member of "OIL team" are determined
- **THEN** they are "Lab" and "Building"

#### Scenario: Group schedule does not apply to others
- **GIVEN** the same resource
- **WHEN** the applicable schedules for a user who is not in "OIL team" are determined
- **THEN** it is only "Lab"

#### Scenario: Same group twice
- **WHEN** a resource is saved with two group schedules for "OIL team"
- **THEN** the save is rejected with the message that the group is used twice

### Requirement: Booking access
A resource SHALL be either bookable by all signed-in users or only by members of at least one selected group. Saving a resource restricted to groups without any group SHALL be rejected.

#### Scenario: Bookable by all
- **GIVEN** "Coffee machine" is bookable by all
- **WHEN** access is checked for any signed-in user
- **THEN** the user may book it

#### Scenario: Restricted to a group
- **GIVEN** "Laser cutter" is restricted to group "Laser"
- **WHEN** access is checked for a user who is not in "Laser"
- **THEN** the result is "no permission for this resource"

#### Scenario: Restricted without group
- **WHEN** a resource restricted to groups is saved without a group
- **THEN** the save is rejected with a message at the access setting

### Requirement: Booking end relative to opening hours
Each resource SHALL have one end rule: "within opening hours" (default; the whole interval lies inside one applicable schedule), "end may exceed opening hours" (only the start lies in an open window), or "end in a later opening window" (start and end lie in open windows of the same applicable schedule; closed time between is allowed).

#### Scenario: 3D printer runs past closing
- **GIVEN** "3D printer" with rule "end may exceed opening hours" and schedule "Lab" open Monday 12:00–20:00
- **WHEN** the interval Monday 18:00 to Tuesday 08:00 is checked
- **THEN** the interval fits the opening hours

#### Scenario: Loan over the weekend
- **GIVEN** "Camera" with rule "end in a later opening window" and "Lab" open Friday and Monday 12:00–20:00
- **WHEN** the interval Friday 18:00 to Monday 13:00 is checked
- **THEN** the interval fits the opening hours

#### Scenario: Loan ending while closed
- **GIVEN** the same "Camera"
- **WHEN** the interval Friday 18:00 to Sunday 10:00 is checked
- **THEN** the result is "outside opening hours"

#### Scenario: Default rule
- **GIVEN** "Laser cutter" with rule "within opening hours" and "Lab" open Monday 12:00–20:00
- **WHEN** the interval Monday 19:00–21:00 is checked
- **THEN** the result is "outside opening hours"

### Requirement: Any applicable schedule suffices
An interval SHALL fit the opening hours if it satisfies the end rule for at least one applicable schedule of the user. Windows of different schedules SHALL NOT be combined.

#### Scenario: Group member books during building hours
- **GIVEN** "Laser cutter" with default "Lab" (Monday 12:00–20:00) and group schedule "OIL team" → "Building" (Monday 07:00–22:00)
- **WHEN** a member of "OIL team" checks Monday 08:00–09:00
- **THEN** the interval fits the opening hours

### Requirement: Materials
A resource SHALL have zero or more materials, each with a name (required, at most 100 characters, unique per resource case-insensitively), a price per hour (≥ 0, at most 2 decimals) and a price mode "adds to resource price" or "replaces resource price". A resource SHALL have a flag "material required".

#### Scenario: Add materials
- **WHEN** "3D printer" is saved with materials "PLA" (0.50, adds) and "rPLA" (0.50, adds)
- **THEN** both materials belong to "3D printer"

#### Scenario: Duplicate material
- **WHEN** "3D printer" is saved with materials "PLA" and "pla"
- **THEN** the save is rejected with the message that the material name is used twice

#### Scenario: Material required without materials
- **WHEN** a resource is saved with "material required" and no material
- **THEN** the save is rejected with a message at the materials

### Requirement: Price per hour of a booking
For a resource and an optional material, the system SHALL return the price per hour: the resource price without material, resource price plus material price for mode "adds", or the material price for mode "replaces".

#### Scenario: Material adds
- **GIVEN** "3D printer" with price 1.00 and "PLA" 0.50 (adds)
- **WHEN** the price per hour with "PLA" is requested
- **THEN** it is 1.50

#### Scenario: Material replaces
- **GIVEN** "3D printer" with price 1.00 and "Resin" 3.00 (replaces)
- **WHEN** the price per hour with "Resin" is requested
- **THEN** it is 3.00

### Requirement: Booking rule check
For a user, a resource, an interval (start inclusive, end exclusive) and an optional material, the system SHALL report every violated rule: no permission, start or end not on a slot boundary, duration shorter than the minimum, outside opening hours, material missing although required, material not of this resource. An empty result SHALL mean the request satisfies the resource rules.

#### Scenario: All rules satisfied
- **GIVEN** "Laser cutter" bookable by all, slot length 30, minimum 60, "Lab" open Monday 12:00–20:00
- **WHEN** Monday 13:00–14:00 is checked
- **THEN** no violation is reported

#### Scenario: Several violations
- **GIVEN** the same resource
- **WHEN** Monday 13:10–13:40 is checked
- **THEN** "not on a slot boundary" and "shorter than the minimum duration" are reported

#### Scenario: Material required
- **GIVEN** "3D printer" with "material required"
- **WHEN** an interval without material is checked
- **THEN** "material required" is reported

### Requirement: Delete a resource
An authorized user SHALL delete a resource after confirmation. Deleting SHALL remove its materials, booking access and group schedules.

#### Scenario: Delete resource
- **GIVEN** "Old printer" with two materials
- **WHEN** an authorized user deletes it and confirms
- **THEN** "Old printer" and its materials no longer exist

### Requirement: Log resource changes
The system SHALL write a log entry with user and resource name when a resource is created, changed or deleted.

#### Scenario: Log deletion
- **WHEN** a user deletes "Old printer"
- **THEN** a log entry names the user and "Old printer"
