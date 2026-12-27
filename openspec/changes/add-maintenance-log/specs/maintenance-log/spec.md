## Purpose

Records maintenance, inspections, repairs, defects and notes per resource and instance, so that the people who look after devices can see what was done, when and by whom.

## ADDED Requirements

### Requirement: Permission "Maintain resources"
The permission catalog SHALL contain "Maintain resources" in the category "Resources". Holders SHALL see the maintenance log of every resource and add, change and delete its entries. Nobody else SHALL see or change maintenance entries; "Manage resources" SHALL NOT include it.

#### Scenario: Manage resources without maintenance
- **GIVEN** "jdoe" holds "Manage resources" but not "Maintain resources"
- **WHEN** "jdoe" adds a maintenance entry to "Laser cutter"
- **THEN** the entry is rejected because "jdoe" does not hold "Maintain resources"

#### Scenario: Holder adds an entry
- **GIVEN** "jdoe" holds "Maintain resources"
- **WHEN** "jdoe" adds a maintenance entry to "Laser cutter"
- **THEN** "Laser cutter" has the entry

### Requirement: Maintenance entry data
A maintenance entry SHALL belong to one resource and have a date (not after today), a type ("maintenance", "inspection", "repair", "defect" or "note"), an optional instance of the resource, a description (required, at most 2000 characters after trimming), its author, its creation time and the time of its last change.

#### Scenario: Add an entry
- **GIVEN** "Prusa MK4" has the instances "1" and "2" and today is 2027-03-10
- **WHEN** "jdoe" adds an entry of type "repair" for instance "2" dated 2027-03-09 with the description "Replaced nozzle"
- **THEN** "Prusa MK4" has that entry with author "jdoe"

#### Scenario: Entry for the whole resource
- **WHEN** "jdoe" adds an entry to "Prusa MK4" without an instance
- **THEN** the entry is saved for the whole resource

#### Scenario: Date in the future
- **GIVEN** today is 2027-03-10
- **WHEN** an entry dated 2027-03-11 is saved
- **THEN** the save is rejected with a message at the date

#### Scenario: Missing description
- **WHEN** an entry without description is saved
- **THEN** the save is rejected with a message at the description

### Requirement: Order of entries
The entries of a resource SHALL be ordered by date, newest first; entries of the same date by creation time, newest first.

#### Scenario: Newest first
- **GIVEN** "Laser cutter" has entries dated 2027-01-05 and 2027-02-01
- **WHEN** the entries of "Laser cutter" are listed
- **THEN** the entry of 2027-02-01 comes first

### Requirement: Change and delete entries
Every holder of "Maintain resources" SHALL change and delete every entry, also entries of other authors. Changing SHALL keep the author and the creation time and set the time of the last change.

#### Scenario: Correct an entry of another author
- **GIVEN** "asmith" added an entry to "Laser cutter"
- **WHEN** "jdoe" changes its description and saves
- **THEN** the entry has the new description, author "asmith" and a new time of last change

#### Scenario: Delete an entry
- **WHEN** "jdoe" deletes an entry of "Laser cutter"
- **THEN** "Laser cutter" no longer has the entry

### Requirement: Entries of removed instances
When an instance is removed from a resource, its entries SHALL stay and keep showing the name the instance had. When an instance is renamed, its entries SHALL show the new name.

#### Scenario: Instance removed
- **GIVEN** "Prusa MK4" has the instances "1" and "2" and an entry for instance "2"
- **WHEN** an authorized user removes instance "2" from "Prusa MK4"
- **THEN** the entry still exists and names the instance "2"

#### Scenario: Instance renamed
- **GIVEN** "Prusa MK4" has an entry for instance "2"
- **WHEN** an authorized user renames instance "2" to "Right"
- **THEN** the entry names the instance "Right"

### Requirement: Last entry per resource and instance
For each resource, and for each instance of a resource with several instances, the system SHALL determine the last entry: the first entry in "Order of entries" of the resource or of that instance. Entries for the whole resource SHALL count for the resource only.

#### Scenario: Last entry of an instance
- **GIVEN** "Prusa MK4" has the instances "1" and "2", a repair of instance "1" on 2027-02-01 and an inspection of the whole resource on 2027-03-01
- **WHEN** the last entries are determined
- **THEN** the last entry of "Prusa MK4" is the inspection, of instance "1" the repair and instance "2" has none

### Requirement: Maintenance in the event log
Creating, changing and deleting a maintenance entry SHALL be recorded in the event log with the acting user, the resource name, the instance name if any and the type.

#### Scenario: Log a new entry
- **WHEN** "jdoe" adds a repair of instance "2" of "Prusa MK4"
- **THEN** the event log shows that "jdoe" added a repair of "Prusa MK4" instance "2"

### Requirement: Author of deleted accounts
When the author's account is deleted, the entries SHALL stay and show "deleted user" as author, also with "delete owned data".

#### Scenario: Author deleted
- **GIVEN** "asmith" added an entry to "Laser cutter"
- **WHEN** the account "asmith" is deleted
- **THEN** the entry still exists and shows "deleted user"
