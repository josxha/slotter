## Purpose

Pages to view and record maintenance: the overview of all resources with their last entry, the maintenance log of one resource, the entry form, navigation entry and localization.

## ADDED Requirements

### Requirement: Permission for maintenance pages
Only signed-in users holding "Maintain resources" SHALL access `/maintenance` and `/maintenance/{resourceId}`. Anonymous visitors SHALL be redirected to sign-in.

#### Scenario: Unauthorized user
- **GIVEN** a user who holds every permission but not "Maintain resources"
- **WHEN** the user opens `/maintenance`
- **THEN** the access denied page is shown

#### Scenario: Anonymous visitor
- **WHEN** a visitor who is not signed in opens `/maintenance`
- **THEN** the sign-in page is shown

### Requirement: Navigation entry
The navigation SHALL show "Maintenance" among the entries for daily work, after "Blocks", to users with "Maintain resources".

#### Scenario: Entry shown
- **GIVEN** a user who holds only "Maintain resources"
- **WHEN** the user opens any page
- **THEN** the navigation shows "Maintenance" and no category heading

### Requirement: Maintenance overview
`/maintenance` SHALL list every resource sorted by group name, then by name, followed by one row per instance for resources with several instances. Each row SHALL show resource, instance, and date, type and description of its last entry (see maintenance-log), or "no entries". A search field SHALL filter by resource, group and instance name, case-insensitive. Selecting a row SHALL open the resource's log.

#### Scenario: Overview with instances
- **GIVEN** "Prusa MK4" has the instances "1" and "2" and a repair of instance "1" on 2027-02-01 "Replaced nozzle"
- **WHEN** the user opens `/maintenance`
- **THEN** the rows "Prusa MK4", "Prusa MK4 · 1" with "2027-02-01", "Repair", "Replaced nozzle" and "Prusa MK4 · 2" with "no entries" are shown

#### Scenario: Search by instance
- **GIVEN** "Prusa MK4" has the instances "Left" and "Right"
- **WHEN** the user searches for "left"
- **THEN** only the row "Prusa MK4 · Left" is shown

### Requirement: Maintenance log page
`/maintenance/{resourceId}` SHALL show the resource name and its entries in "Order of entries", each with date, type, instance (if any), description, author and, if changed, the time of the last change. For resources with several instances the page SHALL offer a filter by instance; filtering by an instance SHALL show its entries and the entries for the whole resource.

#### Scenario: Show entries
- **GIVEN** "Laser cutter" has an inspection on 2027-03-01 by "jdoe" "Checked mirrors"
- **WHEN** the user opens `/maintenance/{resourceId}` for "Laser cutter"
- **THEN** the entry "2027-03-01", "Inspection", "Checked mirrors", "jdoe" is shown

#### Scenario: Filter by instance
- **GIVEN** "Prusa MK4" has a repair of instance "1", a repair of instance "2" and an inspection of the whole resource
- **WHEN** the user filters by instance "1"
- **THEN** the repair of instance "1" and the inspection are shown

### Requirement: Entry form
The log page SHALL offer to add an entry and to change each entry in a form with date (default today), type (default "maintenance"), instance (only for resources with several instances, default none for the whole resource) and description. Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist.

#### Scenario: Add an entry
- **WHEN** the user adds an entry of type "Repair" for instance "2" with the description "Replaced nozzle" and saves
- **THEN** a success message is shown and the entry is listed first

#### Scenario: Validation error
- **WHEN** the user saves an entry without description
- **THEN** an error is shown at the description and the entered values remain

### Requirement: Delete an entry from the UI
Deleting an entry SHALL require confirming a dialog that names its date and type.

#### Scenario: Cancel deletion
- **WHEN** the user clicks delete on an entry and cancels the dialog
- **THEN** the entry still exists

### Requirement: Localized maintenance pages
All texts of the maintenance pages SHALL be available in English and German, including the entry types; dates SHALL use the culture's format.

#### Scenario: German UI
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/maintenance`
- **THEN** all labels are German
