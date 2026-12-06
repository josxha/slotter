## MODIFIED Requirements

### Requirement: User menu
The app bar SHALL show a user menu at the right. For signed-in users it SHALL show the user's first and last name, or the user name if both are empty (an icon only on small screens), and offer "Profile" and "Log out". For anonymous visitors it SHALL offer "Log in" and "Register". The navigation drawer SHALL NOT contain these entries.

#### Scenario: Signed-in user
- **GIVEN** signed-in user "jdoe" is named Jane Doe
- **WHEN** "jdoe" opens the user menu
- **THEN** the app bar shows "Jane Doe", the menu shows "Profile" and "Log out" and the drawer has no profile or log-out entry

#### Scenario: Anonymous visitor
- **WHEN** an anonymous visitor opens the user menu
- **THEN** it shows "Log in" and "Register"
