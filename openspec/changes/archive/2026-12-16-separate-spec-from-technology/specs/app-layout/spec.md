## MODIFIED Requirements

### Requirement: Browser tab title
The browser tab title SHALL be "{page name} | {instance name}". The instance name SHALL come from the setting `App:Name` (default "Slotter", not empty) and SHALL also be shown in the page header.

#### Scenario: Resource list
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** a user opens the resource list
- **THEN** the tab title is "Resources | Lab booking"

#### Scenario: Default name
- **WHEN** `App:Name` is not set and a user opens the home page
- **THEN** the tab title is "Home | Slotter"

### Requirement: User menu
Every page, including sign-in, registration and profile pages, SHALL offer a user menu in the page header. For signed-in users it SHALL show the user's first and last name, or the user name if both are empty (on small screens it may show only a symbol), and offer "Profile" and "Log out". For anonymous visitors it SHALL show "Log in" and offer "Log in" and "Register". The navigation SHALL NOT contain these entries.

#### Scenario: Signed-in user
- **GIVEN** signed-in user "jdoe" is named Jane Doe
- **WHEN** "jdoe" opens the user menu
- **THEN** the page header shows "Jane Doe", the menu shows "Profile" and "Log out" and the navigation has no profile or log-out entry

#### Scenario: Anonymous visitor
- **WHEN** an anonymous visitor opens the user menu
- **THEN** it shows "Log in" and "Register"

#### Scenario: Sign-in page
- **WHEN** an anonymous visitor opens the sign-in page
- **THEN** the page header offers the user menu and the language selection like every other page

### Requirement: Language selection
Every page SHALL offer a language selection in the page header that shows the current language and lists all supported languages. Choosing one SHALL reload the current page in that language.

#### Scenario: Switch to German
- **WHEN** a user on `/resources` chooses "Deutsch"
- **THEN** `/resources` is shown in German

#### Scenario: Switch on the registration page
- **WHEN** a visitor on the registration page chooses "Deutsch" in the language selection
- **THEN** the registration page is shown in German

## REMOVED Requirements

### Requirement: Neutral colours
**Reason**: Concrete colours are design, not a requirement. They live in the theme of the code; a colour change needs no spec change. Contrast requirements follow in their own change (issue #83).
**Migration**: None. The colours stay as they are.
