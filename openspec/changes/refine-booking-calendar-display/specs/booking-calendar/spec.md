## MODIFIED Requirements

### Requirement: Day navigation
The page SHALL offer previous, next, today and a date picker. In the day view, previous and next SHALL move to the nearest day on which a shown resource is open for any role or has a booking (within one year, else one day). In the week view they SHALL move by one week. The shown date, the view, the selected groups and the selected resources SHALL be part of the URL (`/calendar?date=2026-03-02&view=week&group=1&resource=3`), so that opening the URL shows the same view.

#### Scenario: Next day
- **GIVEN** the calendar shows Monday 2 March 2026 and resources are open Monday to Friday
- **WHEN** the user selects next day
- **THEN** Tuesday 3 March 2026 is shown and the URL contains `date=2026-03-03`

#### Scenario: Skip the weekend
- **GIVEN** the calendar shows Friday 6 March 2026, the shown resources are closed on the weekend for every role and nothing is booked then
- **WHEN** the user selects next day
- **THEN** Monday 9 March 2026 is shown

#### Scenario: Today on a closed day
- **GIVEN** today is Sunday and nothing is open
- **WHEN** the user selects today
- **THEN** Sunday is shown with "No resource is open on this day."

### Requirement: Group filter
The page SHALL offer to select one or more resource groups that have resources, and one or more single resources. The rows SHALL be limited to the resources of the selected groups together with the selected resources; without selection all resources SHALL be shown.

#### Scenario: Filter by group
- **GIVEN** "Prusa MK4" in group "3D printing" and "Laser cutter" in group "Laser"
- **WHEN** the user selects the group "Laser"
- **THEN** only the row "Laser cutter" is shown

#### Scenario: Filter by resource
- **GIVEN** "Prusa MK4" and "Prusa XL" in group "3D printing" and "Laser cutter" in group "Laser"
- **WHEN** the user selects the resource "Prusa XL"
- **THEN** only the row "Prusa XL" is shown
- **AND** the URL contains the resource

#### Scenario: Group and resource together
- **GIVEN** "Prusa MK4" and "Prusa XL" in group "3D printing" and "Laser cutter" in group "Laser"
- **WHEN** the user selects the group "Laser" and the resource "Prusa XL"
- **THEN** the rows "Prusa XL" and "Laser cutter" are shown and "Prusa MK4" is not

### Requirement: Shown time range
The columns SHALL span the full hours from the earliest opening to the latest closing of the shown resources on that day, for the opening hours of any role. Entries reaching beyond SHALL be cut at the edge; only a booking entirely outside these hours SHALL extend the range. Periods outside the opening hours that apply to the viewer SHALL be marked as closed per row, and on today time before now as past. Without opening hours and bookings the page SHALL say "No resource is open on this day."

#### Scenario: Range from opening hours
- **GIVEN** "Laser cutter" opens Monday 12:00–18:00 and "Prusa MK4" Monday 09:30–16:00
- **WHEN** the user opens Monday
- **THEN** the columns span 09:00–18:00 and "Laser cutter" is marked as closed 09:00–12:00

#### Scenario: Booking beyond closing
- **GIVEN** "Laser cutter" is the only resource, opens Monday 12:00–18:00 and is booked Monday 17:00–22:00
- **WHEN** the user opens Monday
- **THEN** the columns span 12:00–18:00 and the booking shows "17:00–22:00"

#### Scenario: Booking outside opening hours
- **GIVEN** "Laser cutter" is the only resource, opens Monday 12:00–18:00 and is booked Monday 19:00–20:00
- **WHEN** the user opens Monday
- **THEN** the columns span 12:00–20:00

#### Scenario: Blocked time beyond opening hours
- **GIVEN** "Laser cutter" is the only resource, opens Monday 12:00–18:00 and is blocked Monday 08:00–20:00 with reason "Out of order"
- **WHEN** the user opens Monday
- **THEN** the columns span 12:00–18:00

#### Scenario: Closed day
- **GIVEN** no resource opens on Sunday and no booking exists on Sunday
- **WHEN** the user opens Sunday
- **THEN** the page shows "No resource is open on this day."

### Requirement: Compact rows for instances
Bookings of a resource SHALL be placed on as few rows as possible, so that overlapping bookings use different rows (see "Blocked instances in rows"). A resource with one instance SHALL have one row named "{name}". A resource with several instances SHALL get one more free row only if its rows with entries are fewer than its instances, so that it never has more rows than instances; without a free row, the free slots of the other rows stay selectable. Only its top row SHALL be named, "{name} ({n}×)" with n its instances. Rows SHALL NOT represent specific instances.

#### Scenario: Four laser cutters, two bookings at once
- **GIVEN** "LS200" with 4 instances is booked Monday 13:00–14:00 and 13:30–15:00
- **WHEN** the user opens Monday
- **THEN** "LS200" has 3 rows: 2 with one booking each and a free row
- **AND** only the top row is named "LS200 (4×)"

#### Scenario: Adjacent bookings share a row
- **GIVEN** "LS200" with 4 instances is booked Monday 13:00–14:00 and 14:00–15:00
- **WHEN** the user opens Monday
- **THEN** "LS200" has 2 rows: 1 with both bookings and a free row

#### Scenario: No bookings
- **GIVEN** "LS200" with 4 instances has no booking on Monday
- **WHEN** the user opens Monday
- **THEN** "LS200" has 1 row named "LS200 (4×)"

#### Scenario: All instances used at one moment
- **GIVEN** "Prusa MK4" with 2 instances is booked Monday 13:00–14:00 twice
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows with one booking each and no free row
- **AND** the slots outside 13:00–14:00 are selectable in both rows

#### Scenario: Partial block
- **GIVEN** "Prusa MK4" with 2 instances has 1 instance blocked Monday 08:00–18:00
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows: 1 with the blocked time and a free row

#### Scenario: All instances blocked
- **GIVEN** "Prusa MK4" with 2 instances has both instances blocked all Monday
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows with the blocked time and no free row

#### Scenario: All instances blocked for some hours
- **GIVEN** "Prusa MK4" with 2 instances has both instances blocked Monday 08:00–10:00 and is open until 18:00
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows without free row
- **AND** the slots from 10:00 are selectable in both rows

#### Scenario: Two blocked times together
- **GIVEN** "Prusa MK4" with 2 instances has 1 instance blocked Monday 08:00–12:00 and 1 instance blocked 10:00–14:00
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows with the blocked times and no free row

#### Scenario: One instance
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 13:00–14:00
- **WHEN** the user opens Monday
- **THEN** "Laser cutter" has one row with the booking and free slots before and after it

## ADDED Requirements

### Requirement: Related entries
Pointing at or focusing an entry SHALL highlight every entry of the same booking, event or blocked time in the shown days, so that the parts of an entry over several days or rows can be told apart from other entries.

#### Scenario: Booking over two days
- **GIVEN** "jdoe" booked "Prusa MK4" Monday 16:00 to Tuesday 10:00
- **WHEN** the user opens the week view
- **AND** the user points at the booking on Monday
- **THEN** the booking is highlighted on Monday and Tuesday
- **AND** no other entry is highlighted

### Requirement: Legend of entries
Besides the coloured schedules (see "Coloured opening hours"), the legend SHALL show a sample and a name for each kind of entry in the shown days: "My booking" (bookings for the viewer), "Booked" (bookings of other users), "Event" (bookings of events) and "Blocked". Kinds that do not occur in the shown days SHALL be left out. Entries of each kind SHALL be distinguishable from the other kinds.

#### Scenario: Legend with own and other bookings
- **GIVEN** "jdoe" booked "Laser cutter" Monday 13:00–14:00 and "asmith" booked it 15:00–16:00
- **WHEN** "jdoe" opens Monday
- **THEN** the legend shows "My booking" and "Booked"
- **AND** the legend does not show "Event" or "Blocked"

#### Scenario: Legend with event and blocked time
- **GIVEN** the event "Laser cutter introduction" uses "Laser cutter" Monday 09:45–11:15 and "Prusa MK4" is blocked Monday 08:00–18:00 with reason "Maintenance"
- **WHEN** "jdoe" opens Monday
- **THEN** the legend shows "Event" and "Blocked"
