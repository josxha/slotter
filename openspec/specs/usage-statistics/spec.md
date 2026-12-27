# usage-statistics Specification

## Purpose

Defines usage statistics of resources: which bookings count, the measures per resource, resource group and in total, the period and who may view them.

## Requirements

### Requirement: Permission to view statistics
The permission catalog SHALL contain "View statistics" in the category "Resources". Only holders SHALL get statistics. Statistics SHALL cover every resource, regardless of booking access.

#### Scenario: Without permission
- **GIVEN** "jdoe" holds "Manage resources" but not "View statistics"
- **WHEN** "jdoe" requests statistics for the last 30 days
- **THEN** the request is rejected

#### Scenario: Resource without booking access
- **GIVEN** "jdoe" holds "View statistics" and "Laser cutter" is bookable only by role "Staff", which "jdoe" does not hold
- **WHEN** "jdoe" requests statistics for the last 30 days
- **THEN** the statistics contain "Laser cutter"

### Requirement: Counted bookings
Statistics SHALL count bookings that are not cancelled and whose start lies in the period. A counted booking SHALL count with its whole duration and total, also if it ends after the period. Bookings that are instances of events SHALL count like other bookings.

#### Scenario: Cancelled booking
- **GIVEN** two bookings of "Laser cutter" in the period, one of them cancelled
- **WHEN** statistics are requested for the period
- **THEN** "Laser cutter" has 1 booking

#### Scenario: Booking across the end of the period
- **GIVEN** a booking of "Laser cutter" from 2026-11-30 22:00 to 2026-12-01 02:00
- **WHEN** statistics are requested from 2026-11-01 to 2026-11-30
- **THEN** "Laser cutter" has 1 booking with 4 booked hours

#### Scenario: Booking before the period
- **GIVEN** a booking of "Laser cutter" from 2026-10-31 22:00 to 2026-11-01 02:00
- **WHEN** statistics are requested from 2026-11-01 to 2026-11-30
- **THEN** "Laser cutter" has 0 bookings

### Requirement: Period
The period SHALL be given as from and to date, both inclusive, in the installation's local time zone. The from date SHALL NOT be after the to date. The period SHALL NOT be longer than 10 years (3653 days). Without input the period SHALL be the 30 days that end today.

#### Scenario: Default period
- **GIVEN** today is 2026-12-24
- **WHEN** statistics are requested without a period
- **THEN** the period is 2026-11-25 to 2026-12-24

#### Scenario: Invalid period
- **WHEN** statistics are requested from 2026-12-10 to 2026-12-01
- **THEN** the request is rejected because the from date is after the to date

#### Scenario: Period too long
- **WHEN** statistics are requested from 2010-01-01 to 2026-12-24
- **THEN** the request is rejected because the period is longer than 10 years

### Requirement: Measures per resource
For each resource the statistics SHALL give the number of counted bookings, the booked hours (sum of durations) and the revenue (sum of booking totals at the prices stored with the booking). Revenue SHALL NOT depend on the payment status. Resources without counted bookings SHALL appear with zeros.

#### Scenario: Hours and revenue
- **GIVEN** "Laser cutter" costs 10.00 per hour and has bookings of 2 and 1.5 hours in the period, one paid and one not
- **WHEN** statistics are requested for the period
- **THEN** "Laser cutter" has 2 bookings, 3.5 booked hours and revenue 35.00

#### Scenario: Unused resource
- **GIVEN** "Sewing machine" has no booking in the period
- **WHEN** statistics are requested for the period
- **THEN** "Sewing machine" has 0 bookings, 0 booked hours and revenue 0.00

### Requirement: Sums per group and in total
The statistics SHALL sum the measures of a resource group's resources for each group and of all resources as total. Changing a resource's group SHALL move all its counted bookings to the new group.

#### Scenario: Group sum
- **GIVEN** "Prusa MK4" with 3 booked hours and "Bambu X1" with 2 booked hours are in group "3D printers"
- **WHEN** statistics are requested for the period
- **THEN** "3D printers" has 5 booked hours

### Requirement: Usage over time
The statistics SHALL give the booked hours of the selected scope per day of the period, per week (starting Monday) for periods longer than 92 days, and per month for periods longer than 2 years. A booking SHALL count in the interval that contains its start.

#### Scenario: Daily values
- **GIVEN** bookings of "Laser cutter" with 2 hours on 2026-12-01 and 3 hours on 2026-12-03
- **WHEN** statistics are requested from 2026-12-01 to 2026-12-03
- **THEN** the booked hours per day are 2, 0 and 3

#### Scenario: Weekly values
- **WHEN** statistics are requested for a period of 120 days
- **THEN** the booked hours are given per week

### Requirement: Usage per weekday
The statistics SHALL give the booked hours of the selected scope per weekday, Monday to Sunday, by the weekday of the booking's start.

#### Scenario: Weekday sums
- **GIVEN** bookings of "Laser cutter" with 2 hours on Monday 2026-11-30 and 1 hour on Monday 2026-12-07
- **WHEN** statistics are requested from 2026-11-30 to 2026-12-13
- **THEN** Monday has 3 booked hours and the other weekdays 0

### Requirement: Breakdown dimensions
The statistics SHALL offer these dimensions: each option assigned to a resource in the scope, each booking attribute of type `select` or `checkbox`, each booking field of type `select` or `checkbox` of the scope's resources and groups, and each user attribute that the operator enabled for statistics in its configuration (default: not enabled). Booking fields SHALL be matched by field; answers of deleted fields SHALL NOT count.

#### Scenario: Field of another group
- **GIVEN** group "3D printers" has field "Material" and group "Wood shop" has field "Wood type"
- **WHEN** statistics are requested for scope "3D printers"
- **THEN** "Material" is a dimension and "Wood type" is not

#### Scenario: User attribute not enabled for statistics
- **GIVEN** user attribute "Student number" that is not enabled for statistics
- **WHEN** statistics are requested for the period
- **THEN** "Student number" is not a dimension

### Requirement: Values of a dimension
For each dimension the statistics SHALL give, per value, the number of counted bookings and booked hours. Option, attribute and field values SHALL be the ones stored with the booking; user attribute values the current values of the booked-for account. Bookings without a value SHALL count as "No value". Text values SHALL be compared case-insensitively after trimming.

#### Scenario: Values of an option
- **GIVEN** "Prusa MK4" has option "Nozzle" and bookings of 2 hours with "0.4 mm" and 1 hour with "0.6 mm" in the period
- **WHEN** statistics are requested for "Prusa MK4"
- **THEN** dimension "Nozzle" has "0.4 mm" with 1 booking and 2 hours and "0.6 mm" with 1 booking and 1 hour

#### Scenario: User attribute
- **GIVEN** user attribute "Department" enabled for statistics and bookings of "anna" (Department "Physics") and of a deleted account in the period
- **WHEN** statistics are requested for the period
- **THEN** dimension "Department" has "Physics" with 1 booking and "No value" with 1 booking

### Requirement: Many values
A dimension with more than 10 values SHALL give the 10 values with the most booked hours and sum the others as "Other".

#### Scenario: Eleven departments
- **GIVEN** bookings by users of 11 departments in the period
- **WHEN** statistics are requested for the period
- **THEN** dimension "Department" has 10 departments and "Other"

### Requirement: Filter by dimension values
The statistics SHALL be filterable by one or more values per dimension. Values of one dimension SHALL combine with OR, dimensions with AND. Filters SHALL apply to all measures, sums, charts and the export.

#### Scenario: Filter by department
- **GIVEN** bookings of "Laser cutter" by users of "Physics" (2 hours) and "Biology" (1 hour) in the period
- **WHEN** statistics are requested with filter "Department" = "Physics"
- **THEN** "Laser cutter" has 1 booking with 2 booked hours

### Requirement: Export counted bookings
Holders of "View statistics" SHALL download the counted bookings of the scope and filters as CSV (UTF-8, header row in the UI language): one row per booking with resource, group, start, end, booked hours, total, payment status, one column per option, booking attribute and booking field of the dimensions, and one per user attribute of the dimensions. The export SHALL NOT contain names, user names, email addresses, notes or text answers.

#### Scenario: Export columns
- **GIVEN** user attribute "Department" enabled for statistics and one counted booking of "anna"
- **WHEN** the user exports the statistics
- **THEN** the file has one booking row with a "Department" column and no column with the name, user name or email of "anna"

### Requirement: Shared booking fields as one dimension
A booking field SHALL be one dimension, however many groups and resources in the scope use it. Its dimension SHALL be named by the field's name.

#### Scenario: Field shared by groups
- **GIVEN** the field "Paid by" is assigned to groups "3D printers" and "Wood shop", and a booking of each group has "Paid by" = "Invoice" in the period
- **WHEN** statistics are requested for the period
- **THEN** "Paid by" is one dimension with "Invoice" with 2 bookings

#### Scenario: Two fields with the same label
- **GIVEN** group "3D printers" has the field "Purpose (3D printers)" and group "Wood shop" has the field "Purpose (wood shop)", both with the label "Purpose"
- **WHEN** statistics are requested for the period
- **THEN** the dimensions are "Purpose (3D printers)" and "Purpose (wood shop)"

### Requirement: Options with the same shown name as one dimension
Options shown with the same name in the content language (see resource-options, "Shown option name"), compared case-insensitively after trimming, SHALL be one dimension, named by that shown name in the UI language. Their values SHALL be matched by the value name stored with the booking.

#### Scenario: Options with the same display name
- **GIVEN** "Prusa MK4" uses the option "Material" and "Prusa Mini" uses the option "Material (no TPU)" with the display name "Material"
- **AND** a booking of each has "PLA" in the period
- **WHEN** statistics are requested for the period
- **THEN** "Material" is one dimension with "PLA" with 2 bookings
