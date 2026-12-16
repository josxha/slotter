# app-layout Specification

## Purpose

Defines the page header (instance name, language selection, account menu), the browser tab title and what happens after saving a management form.

## Requirements

### Requirement: Browser tab title
The browser tab title SHALL be "{page name} | {instance name}". The instance name SHALL come from the setting `App:Name` (default "Slotter", not empty) and SHALL also be shown in the app bar.

#### Scenario: Resource list
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** a user opens the resource list
- **THEN** the tab title is "Resources | Lab booking"

#### Scenario: Default name
- **WHEN** `App:Name` is not set and a user opens the home page
- **THEN** the tab title is "Home | Slotter"

### Requirement: User menu
The app bar SHALL show a user menu at the right as a dropdown on every page, including sign-in, registration and profile pages. For signed-in users it SHALL show the user's first and last name, or the user name if both are empty (an icon only on small screens), and offer "Profile" and "Log out". For anonymous visitors it SHALL show "Log in" and offer "Log in" and "Register". The navigation drawer SHALL NOT contain these entries.

#### Scenario: Signed-in user
- **GIVEN** signed-in user "jdoe" is named Jane Doe
- **WHEN** "jdoe" opens the user menu
- **THEN** the app bar shows "Jane Doe", the menu shows "Profile" and "Log out" and the drawer has no profile or log-out entry

#### Scenario: Anonymous visitor
- **WHEN** an anonymous visitor opens the user menu
- **THEN** it shows "Log in" and "Register"

#### Scenario: Sign-in page
- **WHEN** an anonymous visitor opens the sign-in page
- **THEN** the app bar shows the user menu and the language selection as dropdowns, not separate buttons

### Requirement: Language selection
The app bar SHALL show a dropdown left of the user menu on every page that shows the current language and lists all supported languages. Choosing one SHALL reload the current page in that language.

#### Scenario: Switch to German
- **WHEN** a user on `/resources` chooses "Deutsch"
- **THEN** `/resources` is shown in German

#### Scenario: Switch on the registration page
- **WHEN** a visitor on the registration page chooses "Deutsch" in the dropdown
- **THEN** the registration page is shown in German

### Requirement: Return to the list after saving
After a successful save, the forms for resources, resource groups, options, opening hours, users and blocked times SHALL show the list of their kind together with the success message. Creating a role SHALL open the new role's page so members can be added; saving an existing role SHALL show the role list. A save with errors SHALL keep the form.

#### Scenario: Save a resource group
- **WHEN** a user saves the resource group "3D printers"
- **THEN** the resource group list is shown with a success message

#### Scenario: Create a role
- **WHEN** a user creates the role "Student assistant"
- **THEN** the page of "Student assistant" is shown with a success message

#### Scenario: Errors keep the form
- **WHEN** a user saves a resource without name
- **THEN** the form stays open with an error at the name

### Requirement: Midnight in times
Times SHALL be shown in the time format of the current language. Midnight SHALL be shown as "00:00" (English "12:00 AM") also when it is the end of a time window or booking; "24:00" SHALL NOT be shown.

#### Scenario: Opening hours until midnight
- **GIVEN** a schedule open Friday 18:00 until the end of the day
- **WHEN** a German user opens the schedule list
- **THEN** Friday shows "18:00–00:00"

#### Scenario: Booking until midnight
- **GIVEN** a booking Monday 22:00 until the end of the day
- **WHEN** a German user opens the booking
- **THEN** the interval reads "Montag, 4. Januar 2027, 22:00–00:00"

### Requirement: Neutral colours
Pages SHALL use a white background and white surfaces, grey dividers and one blue for actions, links and the selected navigation entry. Calendar entries SHALL use light tints that keep their text readable: other bookings grey, own bookings blue, blocked times red.

#### Scenario: Selected navigation entry
- **WHEN** a user opens `/calendar`
- **THEN** the entry "Calendar" is shown in the action blue on a light grey background and the page background is white
