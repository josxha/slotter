## MODIFIED Requirements

### Requirement: Resource data
A resource SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively), an optional description (at most 2000 characters), a number of instances (1–100, default 1), a price (≥ 0, at most 2 decimals) with the price unit "per hour" or "per day", a slot length and an optional minimum booking duration. Price, slot length and minimum duration SHALL come from the group unless overridden (see "Settings from the group").

#### Scenario: Create a resource
- **WHEN** an authorized user saves "Laser cutter" with price 5.00, 1 instance, slot length 30 minutes and default schedule "Lab"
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

### Requirement: Default schedule
Every resource SHALL have exactly one default schedule: its group's, or its own when it overrides the opening hours (see "Settings from the group"). A resource that overrides the opening hours SHALL reference its own default schedule.

#### Scenario: Missing schedule
- **WHEN** a resource that overrides the opening hours is saved without a default schedule
- **THEN** the save is rejected with a message at the schedule

### Requirement: Role schedules
A resource's role schedules SHALL be its group's, or its own when it overrides the opening hours: zero or more pairs of a role and a schedule, at most one per role. For a user, the applicable schedules of a resource SHALL be its default schedule plus its role schedules of all roles the user holds.

#### Scenario: Role schedule applies to holders
- **GIVEN** "Laser cutter" with default schedule "Lab" and role schedule "Staff" → "Building"
- **WHEN** the applicable schedules for a holder of "Staff" are determined
- **THEN** they are "Lab" and "Building"

#### Scenario: Role schedule does not apply to others
- **GIVEN** the same resource
- **WHEN** the applicable schedules for a user without "Staff" are determined
- **THEN** it is only "Lab"

#### Scenario: Same role twice
- **WHEN** a resource is saved with two role schedules for "Staff"
- **THEN** the save is rejected with the message that the role is used twice

### Requirement: Booking access
A resource SHALL be either bookable by all signed-in users or only by holders of at least one selected role, as set by its group or by its own override (see "Settings from the group"). Holders of `Administrator` SHALL always have booking access. Saving a resource restricted to roles without any role SHALL be rejected.

#### Scenario: Bookable by all
- **GIVEN** "Coffee machine" is bookable by all
- **WHEN** access is checked for any signed-in user
- **THEN** the user may book it

#### Scenario: Restricted to a role
- **GIVEN** "Laser cutter" is restricted to role "Laser"
- **WHEN** access is checked for a user without "Laser"
- **THEN** the result is "no permission for this resource"

#### Scenario: Role granted
- **GIVEN** the same resource
- **WHEN** "jdoe" is added to role "Laser" and access is checked again
- **THEN** "jdoe" may book it without signing in again

#### Scenario: Restricted without role
- **WHEN** a resource restricted to roles is saved without a role
- **THEN** the save is rejected with a message at the access setting

### Requirement: Booking end relative to opening hours
Each resource SHALL have one end rule, from its group unless overridden: "within opening hours" (default; the whole interval lies inside one applicable schedule), "end may exceed opening hours" (only the start lies in an open window), or "end in a later opening window" (start and end lie in open windows of the same applicable schedule; closed time between is allowed).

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

### Requirement: Cancellation deadline
A resource SHALL have an optional cancellation deadline in minutes (0–525600) before the start until which users may cancel their own bookings, from its group unless overridden. An empty deadline SHALL mean that users cannot cancel their own bookings of this resource.

#### Scenario: Default for new resources
- **GIVEN** group "Laser cutting" with cancellation deadline 1440 minutes
- **WHEN** an authorized user creates a resource in "Laser cutting" without changing the deadline
- **THEN** the resource has the cancellation deadline 1440 minutes

#### Scenario: Deadline out of range
- **WHEN** a resource is saved with cancellation deadline -5
- **THEN** the save is rejected with a message at the deadline

### Requirement: Buffer times
A resource SHALL have a buffer before and a buffer after each booking in minutes (0–1440), on its slot grid, from its group unless overridden. Buffers SHALL apply to bookings of the resource, including bookings of events, and SHALL NOT be checked against opening hours or blocks.

#### Scenario: Buffer not on the slot grid
- **WHEN** a resource with slot length 30 is saved with buffer after 20
- **THEN** the save is rejected with a message at the buffer after

## ADDED Requirements

### Requirement: Settings from the group
A resource SHALL use each group default (see resource-groups, "Group booking defaults") unless it overrides it. Overrides SHALL exist for: price with unit, slot length, minimum duration, end rule, cancellation deadline, buffers (before and after together), booking access, opening hours (default and role schedules together). An override SHALL replace the group's value; nothing SHALL be merged.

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

### Requirement: Group changes apply
Changing a group default SHALL apply to every resource of the group without that override. Turning an override off SHALL drop the resource's own value, so later changes of the group apply to it.

#### Scenario: Group change applies
- **GIVEN** "Prusa MK4" and "Bambu X1" in group "3D printing" with default schedule "Lab"; "Bambu X1" overrides the opening hours with "Workshop"
- **WHEN** the default schedule of "3D printing" is changed to "Building"
- **THEN** the default schedule of "Prusa MK4" is "Building" and that of "Bambu X1" is "Workshop"

#### Scenario: Deadline change applies
- **GIVEN** "Laser cutter" in group "Laser cutting" with cancellation deadline 1440 minutes
- **WHEN** the cancellation deadline of "Laser cutting" is changed to 2880 minutes
- **THEN** the resource has the cancellation deadline 2880 minutes

#### Scenario: Slot length change applies
- **GIVEN** "Prusa MK4" in group "3D printing" with slot length 30 minutes
- **WHEN** the slot length of "3D printing" is changed to 60 minutes
- **THEN** the resource has the slot length 60 minutes

#### Scenario: Override turned off
- **GIVEN** "Laser cutter" overrides the price with 6.00 per hour in group "Laser cutting" with price 5.00 per hour
- **WHEN** the price override of "Laser cutter" is turned off and the price of "Laser cutting" is changed to 7.00 per hour
- **THEN** the resource "Laser cutter" has the price 7.00 per hour
