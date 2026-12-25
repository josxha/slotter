## MODIFIED Requirements

### Requirement: Language selection
Every page SHALL offer a language selection in the page header that shows the current language and lists all supported languages. Choosing one SHALL reload the current page in that language. For a signed-in user, it SHALL also become the account's preferred language (see account-language).

#### Scenario: Switch to German
- **WHEN** a user on `/resources` chooses "Deutsch"
- **THEN** `/resources` is shown in German

#### Scenario: Switch on the registration page
- **WHEN** a visitor on the registration page chooses "Deutsch" in the language selection
- **THEN** the registration page is shown in German

## ADDED Requirements

### Requirement: Language of signed-in users
While a user is signed in, every page SHALL be shown in the account's preferred language, on every browser, from the next page load. The language chosen in the browser and the browser's language SHALL apply only while signed out or for accounts without a preferred language. After signing out, the browser SHALL show the language last chosen in it.

#### Scenario: Preferred language in another browser
- **GIVEN** "jdoe" has the preferred language German
- **AND** the UI language is English
- **WHEN** "jdoe" opens `/bookings`
- **THEN** `/bookings` is shown in German

#### Scenario: Choice applies in another browser
- **GIVEN** "jdoe" chose "Deutsch" in the language selection in one browser
- **WHEN** "jdoe" opens `/bookings` in another browser
- **THEN** `/bookings` is shown in German

#### Scenario: Language after signing out
- **GIVEN** "jdoe" chose "Deutsch" in the language selection
- **WHEN** "jdoe" logs out
- **THEN** the home page is shown in German
