# booking-fields Specification

## Purpose

Fields defined per resource or resource group that are filled in when booking or as feedback on completion, and how their values are stored.

## Requirements

### Requirement: Field definitions
A resource and a resource group SHALL each have zero to 20 booking fields, ordered, each with a label (at most 200 characters), type `text` (maximum length 1–1000, default 200), `checkbox`, `select` (1–20 choices) or, for feedback only, `checklist` (1–30 items), a required flag, an optional link URL and a phase "when booking" or "feedback" (then also who gives it: "user", "staff", "both" or "either"). A booking SHALL use the fields of its resource's group, then those of its resource.

#### Scenario: Group and resource fields
- **GIVEN** group "3D printing" has the field "Purpose" and "Prusa MK4" in that group has the field "Material colour"
- **WHEN** "jdoe" selects "Prusa MK4" on the booking page
- **THEN** the fields "Purpose" and "Material colour" are shown in this order

### Requirement: Values when booking
Fields with phase "when booking" SHALL be answered like booking attributes (see booking-attributes, "Booking attribute values") when a booking is created or changed. For "any" of a group they SHALL follow the chosen resource.

#### Scenario: Required field missing
- **GIVEN** "Laser cutter" has the required text field "Cost centre"
- **WHEN** "jdoe" books "Laser cutter" without "Cost centre"
- **THEN** the booking is rejected with a message at "Cost centre"

#### Scenario: Value saved
- **GIVEN** "Laser cutter" has the field "Cost centre"
- **WHEN** "jdoe" books "Laser cutter" with "Cost centre" = "4711"
- **THEN** the booking details show "Cost centre: 4711"

### Requirement: Stored values outlive fields
A booking SHALL store the label and the value of each answered field at the time of answering. Changing or removing a field SHALL NOT change stored values. Changing a booking SHALL keep values of fields that no longer exist.

#### Scenario: Field removed
- **GIVEN** a booking of "Laser cutter" with "Cost centre" = "4711"
- **WHEN** the field "Cost centre" is removed from "Laser cutter"
- **THEN** the booking details still show "Cost centre: 4711"

### Requirement: Field values in history and email
Changes of field values SHALL be recorded in the booking history like attributes. The booking confirmation email SHALL list the values of fields asked when booking.

#### Scenario: Value changed by staff
- **GIVEN** a booking of "jdoe" with "Cost centre" = "4711"
- **WHEN** "assistant" changes "Cost centre" to "4712"
- **THEN** the booking has a history entry with field "Cost centre", old value "4711" and new value "4712"
