## MODIFIED Requirements

### Requirement: My bookings
`/bookings` SHALL list the current user's bookings that have not ended, sorted by start, and their event registrations (see event-registration-ui, "Registrations in my bookings"). Cancelled bookings SHALL be shown only with the filter "show cancelled". Holders of "View bookings" SHALL get a second tab "All bookings" (see below). The navigation SHALL have the entry "My bookings" for signed-in users.

#### Scenario: Upcoming bookings
- **GIVEN** "jdoe" has bookings on Monday and Wednesday and one that ended yesterday
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the Monday and Wednesday bookings are listed in this order

#### Scenario: No tab for bookings made for others
- **GIVEN** "assistant" holds "book for others" but not "View bookings"
- **WHEN** "assistant" opens `/bookings`
- **THEN** only the bookings for "assistant" are listed and there are no tabs
