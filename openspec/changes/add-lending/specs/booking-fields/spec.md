# Spec Delta

## MODIFIED Requirements

### Requirement: Field definitions
Booking fields SHALL be defined once in a central list. A field SHALL have a label (at most 200 characters), type `text` (maximum length 1–1000, default 200), `checkbox`, `select` (1–20 choices) or, for feedback and hand-over only, `checklist` (1–30 items), an optional link URL and a phase "when booking", "hand-over" (loans only, given by staff, see lending) or "feedback" (then also who gives it: "user", "staff", "both" or "either"). Labels need not be unique.

#### Scenario: Group and resource fields
- **GIVEN** group "3D printing" has the field "Purpose" and "Prusa MK4" in that group has the field "Material colour"
- **WHEN** "jdoe" selects "Prusa MK4" on the booking page
- **THEN** the fields "Purpose" and "Material colour" are shown in this order

#### Scenario: Hand-over field not asked when booking
- **GIVEN** "Camera" is lendable and has the hand-over field "Device complete and working"
- **WHEN** "jdoe" selects "Camera" on the booking page
- **THEN** the field "Device complete and working" is not shown
