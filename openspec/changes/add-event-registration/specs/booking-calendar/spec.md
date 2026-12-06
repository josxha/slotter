## MODIFIED Requirements

### Requirement: Events in the grid
Bookings and blocked times of an event SHALL show the event name to every viewer, without the responsible user. Blocked times of an event SHALL keep the blocked style. Selecting such an entry SHALL open the event page if the viewer may view the event (see event-registration, "Viewing an event"); otherwise a booking SHALL open its details page if the viewer may open it (own booking, "View bookings" or administrator) and other entries SHALL NOT open.

#### Scenario: Viewer without permissions
- **GIVEN** the event "Laser cutter introduction" uses "Laser cutter" Monday 09:45–11:15 with responsible "assistant", has registration off, and "jdoe" holds neither "View bookings" nor "Manage events"
- **WHEN** "jdoe" opens Monday
- **THEN** "Laser cutter introduction 09:45–11:15" is shown without "assistant" and without a link

#### Scenario: Open for registration
- **GIVEN** the same event with registration on for all signed-in users
- **WHEN** "jdoe" opens Monday and selects the entry
- **THEN** the event page of "Laser cutter introduction" opens with "Register"

#### Scenario: Organizer
- **GIVEN** the same event and "assistant" holds "Manage events"
- **WHEN** "assistant" opens Monday and selects the entry
- **THEN** the event page of "Laser cutter introduction" opens

#### Scenario: Blocked resource of an event
- **GIVEN** the event also blocks "3D printer"
- **WHEN** "jdoe" opens Monday
- **THEN** the row "3D printer" shows "Laser cutter introduction" in the blocked style
