## MODIFIED Requirements

### Requirement: Live updates
An open calendar SHALL show changes to bookings, blocks, resources, opening hours, roles and users made by any user of the instance within a few seconds, without reloading the page. It SHALL also update at least once a minute without changes, so that past time and ended slots stay current.

#### Scenario: Booking by another user
- **GIVEN** "jdoe" has the calendar of Monday open
- **WHEN** "anna" books "Laser cutter" Monday 13:00–14:00
- **THEN** "jdoe" sees "Booked 13:00–14:00" in the row of "Laser cutter" within a few seconds

#### Scenario: Time passes
- **GIVEN** "jdoe" has today's calendar open at 13:00
- **WHEN** it is 13:31
- **THEN** the slot 13:00–13:30 is marked as past and can no longer be selected

### Requirement: Events in the grid
Bookings and blocks of an event SHALL show the event name to every viewer, without the responsible user. Blocks of an event SHALL be shown as blocked. Selecting such an entry SHALL open the event page if the viewer may view the event (see event-registration, "Viewing an event"); otherwise a booking SHALL open its details page if the viewer may open it (own booking or "View bookings") and other entries SHALL NOT open.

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
- **THEN** the row "3D printer" shows "Laser cutter introduction" as blocked

### Requirement: Blocked instances in rows
Each blocked instance SHALL be shown on a row that has no booking at that time, on a new row while the resource has fewer rows than instances, else on top of the row with the fewest blocked entries at that time. Blocks SHALL NOT raise the number of rows above the number of instances; a booking kept during a block SHALL stay visible on top of the block.

#### Scenario: Booking kept during a full block
- **GIVEN** "Prusa MK4" with 5 instances has all instances blocked Monday 08:00–18:00 and a booking 13:00–14:00 was kept
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 5 rows with the block, the booking is shown on top of one of them, and there is no free row

### Requirement: Related entries
Pointing at or focusing an entry SHALL highlight every entry of the same booking, event or block in the shown days, so that the parts of an entry over several days or rows can be told apart from other entries.

#### Scenario: Booking over two days
- **GIVEN** "jdoe" booked "Prusa MK4" Monday 16:00 to Tuesday 10:00 and "asmith" booked it Monday 13:00–14:00
- **WHEN** the user opens the week view
- **AND** the user points at the booking on Monday
- **THEN** the booking is highlighted on Monday and Tuesday
- **AND** no other entry is highlighted

## REMOVED Requirements

### Requirement: Shown time range
**Reason**: Replaced by "Time range shown" to rename scenarios to the term "block".
**Migration**: See "Time range shown"; the rules are unchanged.

### Requirement: Bookings and blocked times in the grid
**Reason**: Replaced by "Bookings and blocks in the grid" to rename scenarios to the term "block".
**Migration**: See "Bookings and blocks in the grid"; the rules are unchanged.

### Requirement: Compact rows for instances
**Reason**: Replaced by "Compact instance rows" to rename scenarios to the term "block".
**Migration**: See "Compact instance rows"; the rules are unchanged.

### Requirement: Legend of entries
**Reason**: Replaced by "Entry legend" to rename scenarios to the term "block".
**Migration**: See "Entry legend"; the rules are unchanged.

## ADDED Requirements

### Requirement: Time range shown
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

#### Scenario: Block beyond opening hours
- **GIVEN** "Laser cutter" is the only resource, opens Monday 12:00–18:00 and is blocked Monday 08:00–20:00 with reason "Out of order"
- **WHEN** the user opens Monday
- **THEN** the columns span 12:00–18:00

#### Scenario: Closed day
- **GIVEN** no resource opens on Sunday and no booking exists on Sunday
- **WHEN** the user opens Sunday
- **THEN** the page shows "No resource is open on this day."

### Requirement: Bookings and blocks in the grid
Each row SHALL show the uncancelled bookings and the blocks of the resource that overlap the day, each from start to end. Blocks SHALL show "Blocked" and their reason.

#### Scenario: Cancelled booking
- **GIVEN** a cancelled booking of "Laser cutter" Monday 13:00–14:00
- **WHEN** the user opens Monday
- **THEN** no booking is shown for "Laser cutter" 13:00–14:00

#### Scenario: Block
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order"
- **WHEN** the user opens Monday
- **THEN** the row "Laser cutter" shows "Blocked: Out of order"

### Requirement: Compact instance rows
Bookings of a resource SHALL be placed on as few rows as possible, so that overlapping bookings use different rows (see "Blocked instances in rows"). A resource with one instance SHALL have one row named "{name}". A resource with several instances SHALL get one more free row only while its rows with entries are fewer than its instances. Only its top row SHALL be named, "{name} ({n}×)" with n its instances. Rows SHALL NOT represent specific instances.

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
- **THEN** "Prusa MK4" has 2 rows: 1 with the block and a free row

#### Scenario: All instances blocked
- **GIVEN** "Prusa MK4" with 2 instances has both instances blocked all Monday
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows with the block and no free row

#### Scenario: All instances blocked for some hours
- **GIVEN** "Prusa MK4" with 2 instances has both instances blocked Monday 08:00–10:00 and is open until 18:00
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows without free row
- **AND** the slots from 10:00 are selectable in both rows

#### Scenario: Two blocks together
- **GIVEN** "Prusa MK4" with 2 instances has 1 instance blocked Monday 08:00–12:00 and 1 instance blocked 10:00–14:00
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 2 rows with the blocks and no free row

#### Scenario: One instance
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 13:00–14:00
- **WHEN** the user opens Monday
- **THEN** "Laser cutter" has one row with the booking and free slots before and after it

### Requirement: Entry legend
Besides the coloured schedules (see "Coloured opening hours"), the legend SHALL show a sample and a name for each kind of entry in the shown days: "My booking" (bookings for the viewer), "Booked" (bookings of other users), "Event" (bookings of events) and "Blocked". Kinds that do not occur in the shown days SHALL be left out. Entries of each kind SHALL be distinguishable from the other kinds.

#### Scenario: Legend with own and other bookings
- **GIVEN** "jdoe" booked "Laser cutter" Monday 13:00–14:00 and "asmith" booked it 15:00–16:00
- **WHEN** "jdoe" opens Monday
- **THEN** the legend shows "My booking" and "Booked"
- **AND** the legend does not show "Event" or "Blocked"

#### Scenario: Legend with event and block
- **GIVEN** the event "Laser cutter introduction" uses "Laser cutter" Monday 09:45–11:15 and "Prusa MK4" is blocked Monday 08:00–18:00 with reason "Maintenance"
- **WHEN** "jdoe" opens Monday
- **THEN** the legend shows "Event" and "Blocked"
