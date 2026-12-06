## MODIFIED Requirements

### Requirement: Details only for viewers
Bookings of events follow "Events in the grid". Without "View bookings" and not administrator, other bookings of other users SHALL show only "Booked" with the interval (no user, note, attribute, option value or price) and SHALL NOT open; own bookings SHALL show "My booking" and open their details page. Holders of "View bookings" and administrators SHALL see the user's name on every booking, own ones included, and open every booking. Own bookings SHALL have their own colour.

#### Scenario: Booking of another user
- **GIVEN** "anna" booked "Laser cutter" Monday 13:00–14:00 and "jdoe" does not hold "View bookings"
- **WHEN** "jdoe" opens Monday
- **THEN** "Booked 13:00–14:00" is shown without "anna" and without a link

#### Scenario: Own booking
- **GIVEN** "jdoe" booked "Laser cutter" Monday 13:00–14:00 and does not hold "View bookings"
- **WHEN** "jdoe" opens Monday and selects the booking
- **THEN** "My booking" is shown in the colour of own bookings and the details page of the booking opens

#### Scenario: Viewer
- **GIVEN** "desk" holds "View bookings" and "anna" booked "Laser cutter" Monday 13:00–14:00
- **WHEN** "desk" opens Monday
- **THEN** the booking shows "Anna Smith" and opens its details page

#### Scenario: Own booking of a viewer
- **GIVEN** "desk" holds "View bookings", is named "Dana Desk" and booked "Laser cutter" Monday 15:00–16:00
- **WHEN** "desk" opens Monday
- **THEN** the booking shows "Dana Desk" in the colour of own bookings

## ADDED Requirements

### Requirement: Events in the grid
Bookings and blocked times of an event SHALL show the event name to every viewer, without the responsible user. Blocked times of an event SHALL keep the blocked style. Selecting such an entry SHALL open the event page if the viewer may view the event ("Manage events"); otherwise a booking SHALL open its details page if the viewer may open it (own booking, "View bookings" or administrator) and other entries SHALL NOT open.

#### Scenario: Viewer without permissions
- **GIVEN** the event "Laser cutter introduction" uses "Laser cutter" Monday 09:45–11:15 with responsible "assistant" and "jdoe" holds neither "View bookings" nor "Manage events"
- **WHEN** "jdoe" opens Monday
- **THEN** "Laser cutter introduction 09:45–11:15" is shown without "assistant" and without a link

#### Scenario: Organizer
- **GIVEN** the same event and "assistant" holds "Manage events"
- **WHEN** "assistant" opens Monday and selects the entry
- **THEN** the event page of "Laser cutter introduction" opens

#### Scenario: Blocked resource of an event
- **GIVEN** the event also blocks "3D printer"
- **WHEN** "jdoe" opens Monday
- **THEN** the row "3D printer" shows "Laser cutter introduction" in the blocked style
