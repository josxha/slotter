## MODIFIED Requirements

### Requirement: User menu
Every page, including sign-in, registration and profile pages, SHALL offer a user menu in the page header. For signed-in users it SHALL show the user's first and last name, or the user name if both are empty (on small screens it may show only a symbol), and offer "Profile" and "Log out". For anonymous visitors it SHALL show "Log in" and offer "Log in" and, while registration is allowed (see local-accounts), "Register". The navigation SHALL NOT contain these entries.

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

#### Scenario: Anonymous visitor without registration
- **GIVEN** the setting `Accounts:AllowRegistration` is `false`
- **WHEN** a visitor who is not signed in opens the user menu
- **THEN** it shows "Log in" but not "Register"
