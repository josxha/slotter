## ADDED Requirements

### Requirement: Calendar page
Signed-in users SHALL have the navigation entry "Calendar" leading to `/calendar`. Users who are not signed in SHALL be sent to sign in. The page SHALL show one day, by default today, with all resources as rows sorted by group (no group last), then name, and the hours of the day as columns.

#### Scenario: Open the calendar
- **GIVEN** "jdoe" is signed in without any permission
- **WHEN** "jdoe" opens `/calendar`
- **THEN** today's calendar with all resources is shown

#### Scenario: Not signed in
- **WHEN** an anonymous visitor opens `/calendar`
- **THEN** the sign-in page is shown

### Requirement: Day navigation
The page SHALL offer previous day, next day, today and a date picker. The shown date and the selected groups SHALL be part of the URL (`/calendar?date=2026-03-02&group=1`), so that opening the URL shows the same view.

#### Scenario: Next day
- **GIVEN** the calendar shows Monday 2 March 2026
- **WHEN** the user selects next day
- **THEN** Tuesday 3 March 2026 is shown and the URL contains `date=2026-03-03`

### Requirement: Group filter
Above the grid the page SHALL show one chip per resource group that has resources. Selecting chips SHALL limit the rows to the resources of the selected groups; without selection all resources SHALL be shown.

#### Scenario: Filter by group
- **GIVEN** "Prusa MK4" in group "3D printing" and "Laser cutter" in group "Laser"
- **WHEN** the user selects the chip "Laser"
- **THEN** only the row "Laser cutter" is shown

### Requirement: Shown time range
The columns SHALL span the full hours from the earliest opening to the latest closing of the shown resources on that day, for the opening hours that apply to the viewer, extended to every booking on that day. Periods outside these opening hours SHALL be shaded per row, and on today time before now SHALL be shaded. Without opening hours and bookings the page SHALL say "No resource is open on this day."

#### Scenario: Range from opening hours
- **GIVEN** "Laser cutter" opens Monday 12:00–18:00 and "Prusa MK4" Monday 09:30–16:00
- **WHEN** the user opens Monday
- **THEN** the columns span 09:00–18:00 and "Laser cutter" is shaded 09:00–12:00

#### Scenario: Closed day
- **GIVEN** no resource opens on Sunday and no booking exists on Sunday
- **WHEN** the user opens Sunday
- **THEN** the page shows "No resource is open on this day."

### Requirement: Bookings and blocked times in the grid
Each row SHALL show the uncancelled bookings and the blocked times of the resource that overlap the day, each from start to end. Blocked times SHALL show "Blocked" and their reason. A booking with several resources SHALL appear in each of its rows.

#### Scenario: Cancelled booking
- **GIVEN** a cancelled booking of "Laser cutter" Monday 13:00–14:00
- **WHEN** the user opens Monday
- **THEN** no booking is shown for "Laser cutter" 13:00–14:00

#### Scenario: Blocked time
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order"
- **WHEN** the user opens Monday
- **THEN** the row "Laser cutter" shows "Blocked: Out of order"

### Requirement: One lane per instance
A row SHALL have one lane per instance of the resource. Overlapping bookings and blocked instances SHALL be placed in different lanes; adjacent ones MAY share a lane. If more entries overlap than the resource has instances, further lanes SHALL be added. Lanes SHALL NOT represent specific instances.

#### Scenario: Two printers
- **GIVEN** "Prusa MK4" with 2 instances is booked Monday 13:00–14:00 and 13:30–15:00
- **WHEN** the user opens Monday
- **THEN** the row "Prusa MK4" has 2 lanes with one booking each

#### Scenario: Partial block
- **GIVEN** "Prusa MK4" with 2 instances has 1 instance blocked Monday 08:00–18:00
- **WHEN** the user opens Monday
- **THEN** one lane shows the blocked time and the other lane is free

### Requirement: Details only for viewers
For users without "View bookings" who are not administrators, bookings of other users SHALL show only "Booked" with the interval: no user, note, attribute, option value or price, and SHALL NOT open. Their own bookings (bookings for them) SHALL show "My booking" and open the booking details page. Holders of "View bookings" and administrators SHALL see the name of the user each booking is for and open every booking.

#### Scenario: Booking of another user
- **GIVEN** "anna" booked "Laser cutter" Monday 13:00–14:00 and "jdoe" does not hold "View bookings"
- **WHEN** "jdoe" opens Monday
- **THEN** "Booked 13:00–14:00" is shown without "anna" and without a link

#### Scenario: Own booking
- **GIVEN** "jdoe" booked "Laser cutter" Monday 13:00–14:00
- **WHEN** "jdoe" selects the booking in the calendar
- **THEN** the details page of the booking is shown

#### Scenario: Viewer
- **GIVEN** "desk" holds "View bookings" and "anna" booked "Laser cutter" Monday 13:00–14:00
- **WHEN** "desk" opens Monday
- **THEN** the booking shows "Anna Smith" and opens its details page

### Requirement: Book from the calendar
The resource name SHALL link to `/book?resource={id}` when the viewer may book the resource for themselves; otherwise it SHALL be plain text.

#### Scenario: Resource without access
- **GIVEN** "jdoe" has no booking access to "Laser cutter"
- **WHEN** "jdoe" opens the calendar
- **THEN** "Laser cutter" is shown without link

### Requirement: Select a time in the grid
In rows of resources the viewer may book for themselves, the viewer SHALL select a time by clicking a slot or by dragging from a start slot to an end slot within one row. The selection SHALL follow the resource's slot grid, last at least the minimum duration from the start slot and cover only free slots: open for the viewer, not ended, and with a free instance. Releasing SHALL open `/book?resource={id}&start={start}&end={end}`.

#### Scenario: Drag over free slots
- **GIVEN** "Laser cutter" (slot 30) is free Monday 13:00–15:00 and "jdoe" may book it
- **WHEN** "jdoe" drags from the slot 13:00 to the slot 14:30
- **THEN** the booking page opens with "Laser cutter", Monday 13:00–15:00

#### Scenario: Click uses the minimum duration
- **GIVEN** "Laser cutter" with slot 30 and minimum duration 60 minutes is free Monday 13:00–14:00
- **WHEN** "jdoe" clicks the slot 13:00
- **THEN** the booking page opens with "Laser cutter", Monday 13:00–14:00

#### Scenario: Selection stops at a booking
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 14:00–15:00
- **WHEN** "jdoe" drags from 13:00 to 15:30
- **THEN** the selection ends at 14:00

#### Scenario: No selection without access
- **GIVEN** "jdoe" has no booking access to "Laser cutter"
- **WHEN** "jdoe" clicks a free slot of "Laser cutter"
- **THEN** nothing is selected

### Requirement: Localized calendar
All texts of the calendar SHALL be available in English and German. Times SHALL be local wall-clock times of the installation in the format of the UI language.

#### Scenario: German calendar
- **WHEN** a user with German UI opens `/calendar`
- **THEN** all labels are German
