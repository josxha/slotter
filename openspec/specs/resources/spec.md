# resources Specification

## Purpose

Defines bookable resources, their prices, who may book them for themselves or for others, which opening hours apply, and the rule check that later booking use cases call.

## Requirements

### Requirement: Resource data
A resource SHALL have a name (required, at most 100 characters after trimming, unique case-insensitively), an optional description (at most 2000 characters), a kind (single resource, set or member, see "Sets and members"), a price (≥ 0, at most 2 decimals) with the price unit "per hour" or "per day", a slot length and an optional minimum booking duration. Price, slot length and minimum duration SHALL come from the group unless overridden (see "Settings from the group").

#### Scenario: Create a resource
- **WHEN** an authorized user saves "Laser cutter" with price 5.00, slot length 30 minutes and default schedule "Lab"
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

### Requirement: Slot length and minimum duration
The slot length SHALL be between 5 minutes and 1 day (1440 minutes) and divide 1440 without remainder. The minimum booking duration SHALL be empty (one slot) or a multiple of the slot length.

#### Scenario: Invalid slot length
- **WHEN** a resource is saved with slot length 25 minutes
- **THEN** the save is rejected because 25 does not divide 1440

#### Scenario: Minimum duration not a multiple
- **WHEN** a resource with slot length 30 minutes is saved with minimum duration 45 minutes
- **THEN** the save is rejected with a message at the minimum duration

#### Scenario: Slot length of one day
- **WHEN** a resource is saved with slot length 1440 minutes
- **THEN** the save succeeds

#### Scenario: Lent by the day
- **GIVEN** "Sewing machine" with slot length 1440 minutes and "Lab" open every day 00:00–24:00
- **WHEN** the interval Monday 00:00 to Tuesday 00:00 is checked
- **THEN** no violation is reported

#### Scenario: Day slots start at midnight
- **GIVEN** the same resource
- **WHEN** the interval Monday 10:00 to Tuesday 10:00 is checked
- **THEN** only "not on a slot boundary" is reported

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

### Requirement: Booking for others
The permission catalog SHALL contain "Book for others". A user holding it (through any role; `Administrator` holds it implicitly) SHALL be allowed to book any resource for another user. The other user SHALL need booking access to the resource unless the booking user also holds "Book without access"; the booking user SHALL NOT need access.

#### Scenario: Student assistant books for a student
- **GIVEN** "Laser cutter" restricted to "Laser"; role "Student assistant" holds the permission "Book for others"; "assistant" holds "Student assistant", "jdoe" holds "Laser"
- **WHEN** "assistant" checks a booking for "jdoe"
- **THEN** no access violation is reported

#### Scenario: Other user lacks access
- **GIVEN** the same resource and "max" without "Laser"; "assistant" does not hold "Book without access"
- **WHEN** "assistant" checks a booking for "max"
- **THEN** "no permission for this resource" is reported for "max"

#### Scenario: Not allowed to book for others
- **GIVEN** "jdoe" holds "Laser" and no role with "Book for others"
- **WHEN** "jdoe" checks a booking for "max"
- **THEN** "not allowed to book for others" is reported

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

### Requirement: Any applicable schedule suffices
An interval SHALL fit the opening hours if it satisfies the end rule for at least one applicable schedule of the user the booking is for. Windows of different schedules SHALL NOT be combined.

#### Scenario: Role holder books during building hours
- **GIVEN** "Laser cutter" with default "Lab" (Monday 12:00–20:00) and role schedule "Staff" → "Building" (Monday 07:00–22:00)
- **WHEN** a holder of "Staff" checks Monday 08:00–09:00
- **THEN** the interval fits the opening hours

### Requirement: Prices per hour and per day of a booking
For a resource and the selected option values (at most one per assigned option), the system SHALL return the price per hour and the price per day. The base price is the resource price, replaced by the price of a selected value with mode "replaces", with the unit of that price. The base price and the prices of all selected values with mode "adds" SHALL each add to the sum of their unit. Each sum SHALL be 0 if it is negative.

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

#### Scenario: Discount
- **GIVEN** "3D printer" with price 1.00 and "Member" -0.30 (adds)
- **WHEN** the price per hour with "Member" is requested
- **THEN** it is 0.70

#### Scenario: Discount larger than the price
- **GIVEN** "3D printer" with price 1.00 and "Free" -2.00 (adds)
- **WHEN** the price per hour with "Free" is requested
- **THEN** it is 0.00

#### Scenario: Day price without value
- **GIVEN** "Sewing machine" with price 20.00 per day
- **WHEN** the price per day without option values is requested
- **THEN** it is 20.00

#### Scenario: Value replaces with another unit
- **GIVEN** "Sewing machine" with price 0.50 per hour and "Lending" 5.00 per day (replaces)
- **WHEN** the price per day with "Lending" is requested
- **THEN** it is 5.00

#### Scenario: No hourly price left after replacing
- **GIVEN** the same resource
- **WHEN** the price per hour with "Lending" is requested
- **THEN** it is 0.00

#### Scenario: Value adds in another unit
- **GIVEN** "Sewing machine" with price 20.00 per day and "Thread" 0.50 per hour (adds)
- **WHEN** the price per hour with "Thread" is requested
- **THEN** it is 0.50

#### Scenario: Discount only reduces its unit
- **GIVEN** "Sewing machine" with price 20.00 per day and "Member" -1.00 per hour (adds)
- **WHEN** the price per day with "Member" is requested
- **THEN** it is 20.00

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

### Requirement: Delete a resource
An authorized user SHALL delete a resource after confirmation. Deleting SHALL remove its option assignments, booking roles, role schedules, its bookings (see bookings) and its place in blocks (see blocks). Options and their values SHALL remain. A set SHALL NOT be deleted while it has members.

#### Scenario: Delete resource
- **GIVEN** "Old printer" uses option "Material"
- **WHEN** an authorized user deletes it and confirms
- **THEN** "Old printer" no longer exists and "Material" still exists

#### Scenario: Delete a booked resource
- **GIVEN** "Old printer" has two bookings
- **WHEN** an authorized user deletes it and confirms
- **THEN** both bookings no longer exist

#### Scenario: Delete a blocked resource
- **GIVEN** a block for "Old printer" and "Laser cutter"
- **WHEN** "Old printer" is deleted
- **THEN** the block remains for "Laser cutter" only

#### Scenario: Delete a set with members
- **GIVEN** the set "Prusa MK4" with the members "Prusa MK4 Left" and "Prusa MK4 Right"
- **WHEN** an authorized user deletes "Prusa MK4"
- **THEN** the deletion is rejected with the message that the set still has members

### Requirement: Log resource changes
The system SHALL record an event in the event log with acting user and resource name when a resource is created, changed or deleted.

#### Scenario: Log deletion
- **WHEN** a user deletes "Old printer"
- **THEN** the event log contains an entry naming the user and "Old printer"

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

### Requirement: Book without access
The permission catalog SHALL contain "Book without access". A user holding it and "Book for others" (`Administrator` holds both implicitly) SHALL be allowed to book for another user who has no booking access to the resource or no permission for a selected option value. It SHALL NOT allow booking for oneself without access.

#### Scenario: Override resource access
- **GIVEN** "Laser cutter" restricted to "Laser"; "staff" holds "Book for others" and "Book without access"; "max" does not hold "Laser"
- **WHEN** "staff" checks a booking for "max"
- **THEN** no access violation is reported

#### Scenario: Override value access
- **GIVEN** "Resin" restricted to "Resin trained"; "max" does not hold it
- **WHEN** "staff" checks a booking with "Resin" for "max"
- **THEN** no access violation is reported

#### Scenario: Without book for others
- **GIVEN** "jdoe" holds "Book without access" and not "Book for others"
- **WHEN** "jdoe" checks a booking for "max"
- **THEN** "not allowed to book for others" is reported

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

### Requirement: Booking horizon
A resource SHALL have an optional booking horizon in minutes (1–525600): how far ahead of the current time a booking may start. It SHALL come from its group unless overridden. An empty horizon SHALL mean no limit.

#### Scenario: Horizon from the group
- **GIVEN** group "Laser cutting" with booking horizon 10080 minutes
- **WHEN** an authorized user creates a resource in "Laser cutting" without changing the horizon
- **THEN** the resource has the booking horizon 10080 minutes

#### Scenario: Invalid horizon
- **WHEN** a resource is saved with booking horizon 0
- **THEN** the save is rejected with a message at the booking horizon

### Requirement: Sets and members
A set SHALL bundle resources, its members (e.g. machines or seats), that users book through the set without choosing one. A member SHALL belong to exactly one set. The instances of a set SHALL be its members; a single resource SHALL have one instance. Bookings SHALL be made for sets and single resources only and SHALL NOT be assigned to a member.

#### Scenario: Instances of a set
- **GIVEN** the set "Prusa MK4" with the members "Prusa MK4 Left" and "Prusa MK4 Right"
- **WHEN** "jdoe" and "asmith" each book "Prusa MK4" Monday 13:00–14:00
- **THEN** both bookings are saved and a third booking at that time is rejected

#### Scenario: Set without members
- **GIVEN** the set "Bambu X1" without members
- **WHEN** "jdoe" books "Bambu X1" Monday 13:00–14:00
- **THEN** the booking is rejected

### Requirement: Members are not bookable
A member SHALL NOT be bookable, also not for others or as a resource an event uses; events MAY block it. A member SHALL have no booking settings, options, booking fields or booking access of its own and SHALL belong to the group of its set.

#### Scenario: Member not bookable
- **GIVEN** the member "Prusa MK4 Left" of the set "Prusa MK4"
- **WHEN** "jdoe" books "Prusa MK4 Left" Monday 13:00–14:00
- **THEN** the booking is rejected

#### Scenario: Member without options
- **WHEN** an authorized user saves the member "Prusa MK4 Left" with the option "Material"
- **THEN** the save is rejected with a message at the options

#### Scenario: Group of the set
- **GIVEN** the set "Prusa MK4" in group "3D printing"
- **WHEN** an authorized user saves the member "Prusa MK4 Left" of "Prusa MK4"
- **THEN** "Prusa MK4 Left" belongs to "3D printing"

### Requirement: Changing the kind of a resource
A member SHALL be moved to another set or out of its set; out of a set it SHALL become a single resource that takes the settings of its group. A resource with upcoming bookings SHALL NOT become a member or a set. A set with members SHALL NOT become a single resource or a member. Changing the group of a set SHALL change the group of its members.

#### Scenario: Booked resource as member
- **GIVEN** "Laser cutter" has a booking tomorrow
- **WHEN** an authorized user makes "Laser cutter" a member of the set "Lasers"
- **THEN** the save is rejected with the message that it has upcoming bookings

#### Scenario: Booked resource as set
- **GIVEN** "Laser cutter" has a booking tomorrow
- **WHEN** an authorized user makes "Laser cutter" a set
- **THEN** the save is rejected with the message that it has upcoming bookings

#### Scenario: Member out of its set
- **GIVEN** the member "Prusa MK4 Left" of the set "Prusa MK4" in group "3D printing"
- **WHEN** an authorized user makes it a single resource
- **THEN** "Prusa MK4 Left" can be booked with the settings of "3D printing" and "Prusa MK4" has one instance less

#### Scenario: Set with members as single resource
- **GIVEN** the set "Prusa MK4" with the member "Prusa MK4 Left"
- **WHEN** an authorized user makes "Prusa MK4" a single resource
- **THEN** the save is rejected with the message that the set still has members
