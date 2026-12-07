## RENAMED Requirements

- FROM: `### Requirement: My bookings`
- TO: `### Requirement: Bookings page`

## MODIFIED Requirements

### Requirement: Bookings page
`/bookings` SHALL list the current user's bookings that have not ended, sorted by start, and their event registrations (see event-registration-ui, "Registrations in my bookings"). Cancelled bookings SHALL be shown only with the filter "show cancelled". Holders of "View bookings" SHALL get a second tab "All bookings" (see below). The navigation entry and the page title SHALL be "Bookings" for signed-in users; the tab of the own bookings SHALL be "My bookings".

#### Scenario: Upcoming bookings
- **GIVEN** "jdoe" has bookings on Monday and Wednesday and one that ended yesterday
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the Monday and Wednesday bookings are listed in this order

#### Scenario: No tab for bookings made for others
- **GIVEN** "assistant" holds "book for others" but not "View bookings"
- **WHEN** "assistant" opens `/bookings`
- **THEN** only the bookings for "assistant" are listed and there are no tabs

#### Scenario: Navigation entry and title
- **GIVEN** a signed-in user
- **WHEN** the user opens `/bookings`
- **THEN** the navigation entry and the page title read "Bookings" (German "Buchungen")
