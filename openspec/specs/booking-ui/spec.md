# booking-ui Specification

## Purpose

Pages to book resources, view a booking, list one's own bookings, and cancel or change bookings.

## Requirements

### Requirement: Navigation entry and page access
Users holding "book resources" SHALL see the navigation entry "Book" leading to `/book`. Other users, also holders of only "book for others", SHALL NOT see the entry and SHALL get "access denied" on `/book`.

#### Scenario: User without booking permission
- **GIVEN** "max" holds "book for others" but not "book resources"
- **WHEN** "max" opens `/book`
- **THEN** the access denied page is shown and the navigation has no "Book" entry

### Requirement: Resource selection
The booking page SHALL let the user choose one or more resources, filterable by group. It SHALL list the resources the user may book for themselves. When staff change a booking, the form SHALL list the resources and option values the booking's user may use, or all with "book without access"; resources already on the booking SHALL stay selectable. `/book?resource={id}` SHALL preselect that resource.

#### Scenario: Only bookable resources
- **GIVEN** "jdoe" holds "book resources" and has access to "Prusa MK4" but not to "Laser cutter"
- **WHEN** "jdoe" opens `/book`
- **THEN** "Prusa MK4" is listed and "Laser cutter" is not

#### Scenario: Values of the booking's user
- **GIVEN** value "Resin" is restricted to a role of "jdoe" that "assistant" does not have
- **WHEN** "assistant" edits a booking of "jdoe" for "Prusa MK4"
- **THEN** "Resin" is offered for "Material"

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
`/bookings/{id}` SHALL show the user the booking is for, the booking user, the interval, the resources with option values and prices, the total, the note, the booking attribute values and the reminder flag. Only the user the booking is for, the booking user, holders of "book for others" and holders of `Administrator` SHALL open it; others SHALL get "not found".

#### Scenario: Foreign booking
- **GIVEN** a booking of "jdoe"
- **WHEN** "anna" opens its details page
- **THEN** "not found" is shown

### Requirement: Localized booking pages
All texts of the booking pages SHALL be available in English and German. Dates and times SHALL be shown as local wall-clock times of the installation.

#### Scenario: German page
- **WHEN** a user with German UI opens `/book`
- **THEN** all labels are German

### Requirement: My bookings
`/bookings` SHALL list the current user's bookings that have not ended, sorted by start, with a second tab for bookings the user made for others. Cancelled bookings SHALL be shown only with the filter "show cancelled". The navigation SHALL have the entry "My bookings" for signed-in users.

#### Scenario: Upcoming bookings
- **GIVEN** "jdoe" has bookings on Monday and Wednesday and one that ended yesterday
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the Monday and Wednesday bookings are listed in this order

### Requirement: Cancel and edit from the details page
The details page SHALL show "Cancel" with a confirmation dialog (stating the deadline for own bookings) and "Edit", opening the booking form at `/bookings/{id}/edit`, only when the user may cancel or change the booking.

#### Scenario: Own booking
- **GIVEN** "jdoe" opens the details of an own booking within the cancellation deadline
- **THEN** "Cancel" is shown and "Edit" is not
