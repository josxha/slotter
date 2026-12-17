## MODIFIED Requirements

### Requirement: Navigation entry and page access
Users holding "Book resources" SHALL see the navigation entry "Book" leading to `/book`. Other users, also holders of only "Book for others", SHALL NOT see the entry and SHALL get "access denied" on `/book`.

#### Scenario: User without booking permission
- **GIVEN** "max" holds "Book for others" but not "Book resources"
- **WHEN** "max" opens `/book`
- **THEN** the access denied page is shown
- **AND** the navigation has no "Book" entry

### Requirement: Localized booking pages
All texts of the booking pages SHALL be available in English and German. Dates and times SHALL be shown as local wall-clock times of the installation.

#### Scenario: German page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/book`
- **THEN** all labels are German

### Requirement: Bookings page
`/bookings` SHALL list the current user's bookings that have not ended, sorted by start, and their event registrations (see event-registration-ui, "Registrations in my bookings"). Cancelled bookings SHALL be shown only with the filter "show cancelled". Holders of "View bookings" SHALL get a second view "All bookings" (see below). The navigation entry and the page title SHALL be "Bookings" for signed-in users; the view of the own bookings SHALL be "My bookings".

#### Scenario: Upcoming bookings
- **GIVEN** "jdoe" has bookings on Monday and Wednesday and one that ended yesterday
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the Monday and Wednesday bookings are listed in this order

#### Scenario: No tab for bookings made for others
- **GIVEN** "assistant" holds "Book for others" but not "View bookings"
- **WHEN** "assistant" opens `/bookings`
- **THEN** only the bookings for "assistant" are listed and there is no view "All bookings"

#### Scenario: Navigation entry and title
- **GIVEN** a user who holds "Book resources"
- **WHEN** the user opens `/bookings`
- **THEN** the navigation entry and the page title read "Bookings" (German "Buchungen")
