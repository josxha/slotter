## ADDED Requirements

### Requirement: Options with booking rules on a resource
A resource SHALL NOT be saved with two assigned options with booking rules (see resource-options, "Booking rules of option values"). The slot length of every value of an assigned option SHALL be a multiple of the slot length of the resource. Saving an option that breaks this for a resource using it SHALL be rejected with the message naming the resource.

#### Scenario: Two options with booking rules
- **GIVEN** options "Booking type" and "Service" each contain a value with slot length 1 day
- **WHEN** a resource is saved with both
- **THEN** the save is rejected with a message at the options

#### Scenario: Value slot length not a multiple of the resource slot length
- **GIVEN** "Sewing machine" with slot length 1 hour uses "Booking type"
- **WHEN** the value "Lending" of "Booking type" is saved with slot length 90 minutes
- **THEN** the save is rejected with the message that "Sewing machine" uses the option

### Requirement: Booking rules of the selected value
If a booking contains a value with booking rules, the duration SHALL be a multiple of the value's slot length, and the value's minimum duration (empty: one slot of the value's slot length, if set) and end rule SHALL replace those of the resource. Start and end SHALL stay on the slot grid of the resource. Settings the value leaves empty SHALL be taken from the resource.

#### Scenario: Lending for two days
- **GIVEN** "Sewing machine" with slot length 1 hour, end rule "within opening hours" and "Lab" open Monday to Friday 12:00–18:00; "Lending" of "Booking type" with slot length 1 day and end rule "end in a later opening window"
- **WHEN** the interval Monday 14:00 to Wednesday 14:00 with "Lending" is checked
- **THEN** no violation is reported

#### Scenario: On site uses the resource rules
- **GIVEN** the same resource and the value "On site" without booking rules
- **WHEN** the interval Monday 14:00 to Tuesday 14:00 with "On site" is checked
- **THEN** the result is "outside opening hours"

#### Scenario: Lending of 30 hours
- **GIVEN** the same resource
- **WHEN** the interval Monday 14:00 to Tuesday 20:00 with "Lending" is checked
- **THEN** "duration not a multiple of the slot length" is reported

## MODIFIED Requirements

### Requirement: Booking rule check
For the booking user, the user the booking is for, a resource, an interval (start inclusive, end exclusive) and the selected option values, the system SHALL report every violated rule: book for others, access, self-booking, slot boundary, duration not a multiple of the slot length of the selected value, minimum duration, opening hours, required option, option of this resource, one value per option, value access. An empty result SHALL mean the request satisfies the resource rules.

#### Scenario: Unknown user
- **WHEN** a booking for a user id that does not exist is checked
- **THEN** only "user not found" is reported

#### Scenario: All rules satisfied
- **GIVEN** "Laser cutter" bookable by all, slot length 30, minimum 60, "Lab" open Monday 12:00–20:00; the user holds "Book resources"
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
