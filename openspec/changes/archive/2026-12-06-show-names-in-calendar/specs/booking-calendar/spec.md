## MODIFIED Requirements

### Requirement: Details only for viewers
Without "View bookings" and not administrator, bookings of other users SHALL show only "Booked" with the interval (no user, note, attribute, option value or price) and SHALL NOT open; own bookings SHALL show "My booking" and open their details page. Holders of "View bookings" and administrators SHALL see the user's name on every booking, own ones included, and open every booking. Own bookings SHALL have their own colour.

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
