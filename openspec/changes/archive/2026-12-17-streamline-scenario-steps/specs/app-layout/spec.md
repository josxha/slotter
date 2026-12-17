## MODIFIED Requirements

### Requirement: Browser tab title
The browser tab title SHALL be "{page name} | {instance name}". The instance name SHALL come from the setting `App:Name` (default "Slotter", not empty) and SHALL also be shown in the page header.

#### Scenario: Resource list
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** an authorized user opens `/resources`
- **THEN** the tab title is "Resources | Lab booking"

#### Scenario: Default name
- **GIVEN** `App:Name` is not set
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the tab title is "Home | Slotter"

### Requirement: User menu
Every page, including sign-in, registration and profile pages, SHALL offer a user menu in the page header. For signed-in users it SHALL show the user's first and last name, or the user name if both are empty (on small screens it may show only a symbol), and offer "Profile" and "Log out". For anonymous visitors it SHALL show "Log in" and offer "Log in" and "Register". The navigation SHALL NOT contain these entries.

#### Scenario: Signed-in user
- **GIVEN** signed-in user "jdoe" is named Jane Doe
- **WHEN** "jdoe" opens the user menu
- **THEN** the page header shows "Jane Doe", the menu shows "Profile" and "Log out" and the navigation has no profile or log-out entry

#### Scenario: Anonymous visitor
- **WHEN** a visitor who is not signed in opens the user menu
- **THEN** it shows "Log in" and "Register"

#### Scenario: Sign-in page
- **WHEN** a visitor who is not signed in opens `/account/login`
- **THEN** the page header offers the user menu and the language selection like every other page

### Requirement: Midnight in times
Times SHALL be shown in the time format of the current language; opening times use 24-hour format (see opening-hours-management-ui). Midnight SHALL be shown as "00:00" (English "12:00 AM") also when it is the end of a time window or booking; "24:00" SHALL NOT be shown.

#### Scenario: Opening hours until midnight
- **GIVEN** a schedule open Friday 18:00 until the end of the day
- **AND** the UI language is German
- **WHEN** an authorized user opens `/opening-hours`
- **THEN** Friday shows "18:00–00:00"

#### Scenario: Booking until midnight
- **GIVEN** a booking Monday 22:00 until the end of the day
- **AND** the UI language is German
- **WHEN** the user opens the details page of the booking
- **THEN** the interval reads "Montag, 4. Januar 2027, 22:00–00:00"
