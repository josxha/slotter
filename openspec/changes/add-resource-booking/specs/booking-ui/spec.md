# Spec Delta

## ADDED Requirements

### Requirement: Navigation entry and page access
Users holding "book resources" or "book for others" SHALL see the navigation entry "Book" leading to `/book`. Other users SHALL NOT see the entry and SHALL get "access denied" on `/book`.

#### Scenario: User without booking permission
- **GIVEN** "max" holds neither "book resources" nor "book for others"
- **WHEN** "max" opens `/book`
- **THEN** the access denied page is shown and the navigation has no "Book" entry

### Requirement: Resource selection
The booking page SHALL let the user choose one or more resources, filterable by group. It SHALL list the resources the user may book for themselves; holders of "book for others" SHALL see all resources. `/book?resource={id}` SHALL preselect that resource.

#### Scenario: Only bookable resources
- **GIVEN** "jdoe" holds "book resources" and has access to "Prusa MK4" but not to "Laser cutter"
- **WHEN** "jdoe" opens `/book`
- **THEN** "Prusa MK4" is listed and "Laser cutter" is not

#### Scenario: Preselected resource
- **WHEN** the user opens `/book?resource=3`
- **THEN** the resource with id 3 is selected

### Requirement: Booking form fields
The form SHALL have a date, a start and an end on the slot grid of the selected resources, a selection per assigned option with the values the user may use, a note and the checkbox "send reminder", on by default.

#### Scenario: Required option
- **GIVEN** "Prusa MK4" with required option "Material"
- **WHEN** the user selects "Prusa MK4"
- **THEN** the form shows a required selection "Material" with the values the user may use

#### Scenario: Time choices follow the slot grid
- **GIVEN** "Prusa MK4" with slot length 30 and "Laser cutter" with slot length 15 are selected
- **WHEN** the user opens the start time selection
- **THEN** only times on both grids (every 30 minutes) are offered

### Requirement: Booking attribute fields
The form SHALL show one field per booking attribute in configuration order: a text field, a checkbox (unchecked by default) or a selection without preselected choice. Required fields SHALL be marked.

#### Scenario: Terms checkbox
- **GIVEN** attribute "terms" of type `checkbox`, required, with a link
- **WHEN** the user opens the page
- **THEN** an unchecked, required checkbox "I accept the terms of use" with the link is shown

### Requirement: Live check and price
While the user edits the form, the page SHALL show the result of the rule and conflict check for the current input, the duration, the price per hour of each resource and the total price in the configured currency. Saving SHALL check again on the server.

#### Scenario: Conflict shown before saving
- **GIVEN** "Laser cutter" is booked Monday 13:00–14:00
- **WHEN** the user selects "Laser cutter" Monday 13:30–14:30
- **THEN** the page shows "Laser cutter is already booked 13:00–14:00" and the save button is disabled

### Requirement: After saving
After a successful save the user SHALL be taken to the booking details page with a success message.

#### Scenario: Save
- **WHEN** "jdoe" saves a valid booking
- **THEN** the details page of the new booking is shown with "Booking saved"

### Requirement: Booking details page
`/bookings/{id}` SHALL show the user the booking is for, the booking user, the interval, the resources with option values and prices, the total, the note, the booking attribute values and the reminder flag. Only the user the booking is for, the booking user and holders of `Administrator` SHALL open it; others SHALL get "not found".

#### Scenario: Foreign booking
- **GIVEN** a booking of "jdoe"
- **WHEN** "anna" opens its details page
- **THEN** "not found" is shown

### Requirement: Localized booking pages
All texts of the booking pages SHALL be available in English and German. Dates and times SHALL be shown as local wall-clock times of the installation.

#### Scenario: German page
- **WHEN** a user with German UI opens `/book`
- **THEN** all labels are German
