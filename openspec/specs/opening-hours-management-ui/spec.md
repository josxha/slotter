# opening-hours-management-ui Specification

## Purpose

Defines the opening hours management pages and who may use them.

## Requirements

### Requirement: Permission to manage opening hours
Only signed-in users with the permission "Manage opening hours" SHALL access `/opening-hours`, `/opening-hours/new` and `/opening-hours/{id}` and change schedules. A user SHALL have this permission if any of their roles holds it.

#### Scenario: Authorized user
- **GIVEN** a user who holds a role with the permission "Manage opening hours"
- **WHEN** the user signs in and opens the opening hours page
- **THEN** the list of schedules is shown

#### Scenario: Unauthorized user
- **GIVEN** a signed-in user without the permission
- **WHEN** the user opens the opening hours page by URL
- **THEN** the access denied page is shown and the navigation shows no opening hours entry

#### Scenario: Anonymous user
- **WHEN** a visitor who is not signed in opens the opening hours page by URL
- **THEN** the visitor is redirected to the sign-in page

### Requirement: List schedules
The management page SHALL list all schedules sorted by name, showing name, parent schedule, validity period and the weekly windows in compact form.

#### Scenario: List shows schedules
- **GIVEN** the schedules "Lab" (parent "Building", valid from 2027-03-01) and "Building"
- **WHEN** an authorized user opens the opening hours page
- **THEN** "Building" is listed before "Lab" and "Lab" shows parent "Building" and the validity start

### Requirement: Create and edit a schedule
An authorized user SHALL create and edit a schedule in one form: name, optional parent, optional validity period, per weekday open or closed with one or more time windows, and the list of exceptions. Validation errors SHALL be shown next to the affected field and nothing SHALL be saved while errors exist.

#### Scenario: Create the lab schedule
- **WHEN** an authorized user creates "Lab" with Monday–Thursday 12:30–18:30 and Friday 12:30–15:30 and saves
- **THEN** the schedule is saved, a success message is shown and the list contains "Lab"

#### Scenario: Add a second window to a day
- **WHEN** the user adds a window to Monday and enters 12:30–13:15 and 13:45–18:30
- **THEN** both windows are saved for Monday

#### Scenario: Closing a weekday removes its windows
- **WHEN** the user switches Wednesday to closed and saves
- **THEN** Wednesday has no windows

#### Scenario: Validation error keeps the form
- **WHEN** the user enters overlapping windows and saves
- **THEN** an error is shown at the affected weekday, nothing is saved and the entered values remain

#### Scenario: Copy windows to other weekdays
- **WHEN** the user copies Monday's windows to Tuesday–Thursday
- **THEN** Tuesday–Thursday show the same windows as Monday (saved with the form)

### Requirement: Manage exceptions in the form
The schedule form SHALL list the schedule's exceptions sorted by start date and SHALL allow adding, editing and removing them (date or date range, reason, closed or own time windows). The exception dialog SHALL NOT close while the reason is empty and SHALL show the error at the reason field.

#### Scenario: Add a holiday
- **WHEN** the user adds a closed exception "Labour Day" on 2027-05-01 and saves
- **THEN** the exception is listed and 2027-05-01 is closed

#### Scenario: Remove an exception
- **WHEN** the user removes the exception "Labour Day" and saves
- **THEN** 2027-05-01 follows the weekly windows again

#### Scenario: Exception without reason
- **WHEN** the user leaves the reason empty in the exception dialog and applies
- **THEN** the dialog stays open and the reason field shows "Reason is required."

### Requirement: Preview effective opening hours
The schedule form SHALL show a week preview of the saved schedule's effective opening hours (including exceptions and parent limits), navigable by week, and mark days changed by an exception with its reason.

#### Scenario: Preview shows parent limit and holiday
- **GIVEN** "Lab" with parent "Building" as in the parent scenarios and a holiday on Monday of the previewed week
- **WHEN** the user opens the preview of that week
- **THEN** Monday shows "closed" with the holiday's reason and the other days show the intersected windows

### Requirement: Delete a schedule from the UI
An authorized user SHALL delete a schedule only after confirming a dialog. If the schedule is in use, the UI SHALL show the rejection message instead.

#### Scenario: Confirmed deletion
- **WHEN** the user deletes "Lab" and confirms
- **THEN** "Lab" disappears from the list and a success message is shown

#### Scenario: Cancelled deletion
- **WHEN** the user deletes "Lab" and cancels the dialog
- **THEN** "Lab" still exists

### Requirement: Localized UI
All texts of the opening hours pages, including validation messages, SHALL be available in English and German following the active UI culture. Opening times SHALL be shown in 24-hour format `HH:mm` in every language, with midnight as "00:00"; dates in the culture's short date format.

#### Scenario: German UI
- **GIVEN** the UI culture is German
- **WHEN** an authorized user opens the opening hours page
- **THEN** all labels, buttons and messages are German

### Requirement: Copy a schedule
The schedule list SHALL offer "copy" for every schedule. It SHALL open the new schedule form filled with the parent, validity, weekly hours and exceptions of that schedule and the name followed by "(copy)". Nothing SHALL be saved until the user saves the form.

#### Scenario: Next semester
- **GIVEN** a schedule "Winter semester" open Monday 09:00–18:00 with an exception on 2026-12-24
- **WHEN** the user chooses "copy", renames it to "Summer semester", changes the validity and saves
- **THEN** a second schedule "Summer semester" exists with the same hours and exception, and "Winter semester" is unchanged

### Requirement: Choose a schedule colour
The schedule form SHALL offer the colour of the schedule, with an empty choice for no colour. The list SHALL show the colour of each schedule. Copying a schedule SHALL copy its colour.

#### Scenario: Colour in the list
- **GIVEN** "Lab" has colour green
- **WHEN** an authorized user opens the opening hours page
- **THEN** "Lab" is listed with colour green

#### Scenario: Copy keeps the colour
- **GIVEN** "Lab" has colour green
- **WHEN** the user copies "Lab"
- **THEN** the new form has colour green
