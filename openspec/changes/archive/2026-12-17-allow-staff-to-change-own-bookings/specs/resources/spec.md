## MODIFIED Requirements

### Requirement: Self-booking permission
The permission catalog SHALL contain "Book resources". A user SHALL be allowed to book a resource for themselves if they hold "Book resources" or "Book for others" (through any role; `Administrator` holds both implicitly) and have booking access to the resource. "Book for others" SHALL include everything "Book resources" allows.

#### Scenario: Prepayment phase
- **GIVEN** "Laser cutter" restricted to "Laser"; "jdoe" holds "Laser" and no role with "Book resources"
- **WHEN** "jdoe" checks a booking for themselves
- **THEN** "self-booking not allowed" is reported

#### Scenario: Self-booking with permission
- **GIVEN** the same resource; "anna" holds "Laser" and "Staff"; "Staff" holds "Book resources"
- **WHEN** "anna" checks a booking for themselves
- **THEN** no access violation is reported

#### Scenario: Staff book for themselves
- **GIVEN** the same resource; "assistant" holds "Laser" and "Student assistant"; "Student assistant" holds "Book for others" and not "Book resources"
- **WHEN** "assistant" checks a booking for themselves
- **THEN** no access violation is reported

#### Scenario: Self-booking requires access
- **GIVEN** the same resource; "max" holds "Staff" and not "Laser"
- **WHEN** "max" checks a booking for themselves
- **THEN** "no permission for this resource" is reported
