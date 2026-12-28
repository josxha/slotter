## MODIFIED Requirements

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

## ADDED Requirements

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
