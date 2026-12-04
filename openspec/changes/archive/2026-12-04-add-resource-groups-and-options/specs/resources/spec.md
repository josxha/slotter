# Spec Delta

## ADDED Requirements

### Requirement: Self-booking permission
The permission catalog SHALL contain "book resources". A user SHALL be allowed to book a resource for themselves if they hold it (through any role; `Administrator` holds it implicitly) and have booking access to the resource.

#### Scenario: Prepayment phase
- **GIVEN** "Laser cutter" restricted to "Laser"; "jdoe" holds "Laser" and no role with "book resources"
- **WHEN** "jdoe" checks a booking for themselves
- **THEN** "self-booking not allowed" is reported

#### Scenario: Self-booking with permission
- **GIVEN** the same resource; "anna" holds "Laser" and "Staff"; "Staff" holds "book resources"
- **WHEN** "anna" checks a booking for themselves
- **THEN** no access violation is reported

#### Scenario: Self-booking requires access
- **GIVEN** the same resource; "max" holds "Staff" and not "Laser"
- **WHEN** "max" checks a booking for themselves
- **THEN** "no permission for this resource" is reported

### Requirement: Book without access
The permission catalog SHALL contain "book without access". A user holding it and "book for others" (`Administrator` holds both implicitly) SHALL be allowed to book for another user who has no booking access to the resource or no permission for a selected option value. It SHALL NOT allow booking for oneself without access.

#### Scenario: Override resource access
- **GIVEN** "Laser cutter" restricted to "Laser"; "staff" holds "book for others" and "book without access"; "max" does not hold "Laser"
- **WHEN** "staff" checks a booking for "max"
- **THEN** no access violation is reported

#### Scenario: Override value access
- **GIVEN** "Resin" restricted to "Resin trained"; "max" does not hold it
- **WHEN** "staff" checks a booking with "Resin" for "max"
- **THEN** no access violation is reported

#### Scenario: Without book for others
- **GIVEN** "jdoe" holds "book without access" and not "book for others"
- **WHEN** "jdoe" checks a booking for "max"
- **THEN** "not allowed to book for others" is reported

## MODIFIED Requirements

### Requirement: Booking for others
The permission catalog SHALL contain "book for others". A user holding it (through any role; `Administrator` holds it implicitly) SHALL be allowed to book any resource for another user. The other user SHALL need booking access to the resource unless the booking user also holds "book without access"; the booking user SHALL NOT need access.

#### Scenario: Student assistant books for a student
- **GIVEN** "Laser cutter" restricted to "Laser"; role "Student assistant" holds the permission "book for others"; "assistant" holds "Student assistant", "jdoe" holds "Laser"
- **WHEN** "assistant" checks a booking for "jdoe"
- **THEN** no access violation is reported

#### Scenario: Other user lacks access
- **GIVEN** the same resource and "max" without "Laser"; "assistant" does not hold "book without access"
- **WHEN** "assistant" checks a booking for "max"
- **THEN** "no permission for this resource" is reported for "max"

#### Scenario: Not allowed to book for others
- **GIVEN** "jdoe" holds "Laser" and no role with "book for others"
- **WHEN** "jdoe" checks a booking for "max"
- **THEN** "not allowed to book for others" is reported

### Requirement: Price per hour of a booking
For a resource and the selected option values (at most one per assigned option), the system SHALL return the price per hour: the resource price, replaced by the price of a selected value with mode "replaces", plus the prices of all selected values with mode "adds".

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

### Requirement: Booking rule check
For the booking user, the user the booking is for, a resource, an interval (start inclusive, end exclusive) and the selected option values, the system SHALL report every violated rule: book for others, access, self-booking, slot boundary, minimum duration, opening hours, required option, option of this resource, one value per option, value access. An empty result SHALL mean the request satisfies the resource rules.

#### Scenario: Unknown user
- **WHEN** a booking for a user id that does not exist is checked
- **THEN** only "user not found" is reported

#### Scenario: All rules satisfied
- **GIVEN** "Laser cutter" bookable by all, slot length 30, minimum 60, "Lab" open Monday 12:00–20:00; the user holds "book resources"
- **WHEN** Monday 13:00–14:00 is checked
- **THEN** no violation is reported

#### Scenario: Several violations
- **GIVEN** the same resource
- **WHEN** Monday 13:10–13:40 is checked
- **THEN** "not on a slot boundary" and "shorter than the minimum duration" are reported

#### Scenario: Material required
- **GIVEN** "3D printer" with "Material" assigned as required
- **WHEN** an interval without a "Material" value is checked
- **THEN** "option required: Material" is reported

#### Scenario: Two values of one option
- **WHEN** a booking with "PLA" and "rPLA" is checked
- **THEN** "more than one value of Material" is reported

### Requirement: Delete a resource
An authorized user SHALL delete a resource after confirmation. Deleting SHALL remove its option assignments, booking roles and role schedules. Options and their values SHALL remain.

#### Scenario: Delete resource
- **GIVEN** "Old printer" uses option "Material"
- **WHEN** an authorized user deletes it and confirms
- **THEN** "Old printer" no longer exists and "Material" still exists

## REMOVED Requirements

### Requirement: Self-booking
**Reason**: Replaced by the permission "book resources" on roles.
**Migration**: After the update no role holds "book resources"; administrators assign it to the roles that may book themselves.

### Requirement: Materials
**Reason**: Replaced by reusable options (capability `resource-options`).
**Migration**: The update converts the materials of all resources into values of one option "Material" and assigns it to these resources; "material required" becomes the "required" flag.
