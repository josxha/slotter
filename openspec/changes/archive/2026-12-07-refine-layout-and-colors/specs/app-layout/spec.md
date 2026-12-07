## MODIFIED Requirements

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

## ADDED Requirements

### Requirement: Neutral colours
Pages SHALL use a white background and white surfaces, grey dividers and one blue for actions, links and the selected navigation entry. Calendar entries SHALL use light tints that keep their text readable: other bookings grey, own bookings blue, blocked times red.

#### Scenario: Selected navigation entry
- **WHEN** a user opens `/calendar`
- **THEN** the entry "Calendar" is shown in the action blue on a light grey background and the page background is white
