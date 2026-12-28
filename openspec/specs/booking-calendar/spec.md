# booking-calendar Specification

## Purpose

Day and week calendar of resources with bookings, blocks and free capacity, and selection of a free time to book.

## Requirements

### Requirement: Calendar page
Signed-in users SHALL have the navigation entry "Calendar" leading to `/calendar`. Users who are not signed in SHALL be sent to sign in. The page SHALL show one day, by default today, or one week, with all single resources and sets as rows sorted by group, then name, and the hours of the day as columns. Members SHALL NOT be shown as rows or offered in the filters.

#### Scenario: Open the calendar
- **GIVEN** "jdoe" holds no permission
- **WHEN** "jdoe" opens `/calendar`
- **THEN** today's calendar with all resources is shown

#### Scenario: Not signed in
- **WHEN** a visitor who is not signed in opens `/calendar`
- **THEN** the sign-in page is shown

#### Scenario: No rows for members
- **GIVEN** the set "Prusa MK4" with the members "Prusa MK4 Left" and "Prusa MK4 Right"
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has rows and "Prusa MK4 Left" and "Prusa MK4 Right" have none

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

### Requirement: Week view
The page SHALL switch between "Day" and "Week". The week view SHALL show the week of the shown date, starting on the first day of the week of the UI language, as one grid per day with the date as heading. It SHALL show only days on which a shown resource is open for any role or has a booking. All grids of the week SHALL use the same hours. Without such a day the page SHALL say "No resource is open in this week."

#### Scenario: Week without weekend
- **GIVEN** the shown resources open Monday to Friday for some role and no booking exists on the weekend
- **WHEN** the user selects "Week" for Wednesday 4 March 2026 in English
- **THEN** the grids for Monday 2 to Friday 6 March are shown and the URL contains `view=week`

#### Scenario: Day open only for another role
- **GIVEN** "Laser cutter" opens Saturday 10:00–14:00 only for role "Staff" and "jdoe" is not in "Staff"
- **WHEN** "jdoe" opens the week view
- **THEN** Saturday is shown and "Laser cutter" is marked as closed on Saturday

#### Scenario: Next week
- **GIVEN** the week view shows the week of Monday 2 March 2026
- **WHEN** the user selects next
- **THEN** the week of Monday 9 March 2026 is shown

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

### Requirement: Details only for viewers
Bookings of events follow "Events in the grid". Without "View bookings", bookings of other users SHALL show only "Booked" with the interval (no user, note, attribute, option value or price) and SHALL NOT open; own bookings SHALL show "My booking" and open their details page. Holders of "View bookings" SHALL see the user's name on every booking, own ones included, and open every booking. Own bookings SHALL be visually distinguishable from other bookings.

#### Scenario: Booking of another user
- **GIVEN** "anna" booked "Laser cutter" Monday 13:00–14:00 and "jdoe" does not hold "View bookings"
- **WHEN** "jdoe" opens Monday
- **THEN** "Booked 13:00–14:00" is shown without "anna" and without a link

#### Scenario: Own booking
- **GIVEN** "jdoe" booked "Laser cutter" Monday 13:00–14:00 and does not hold "View bookings"
- **WHEN** "jdoe" opens Monday and selects the booking
- **THEN** "My booking" is shown distinguishable as own booking and the details page of the booking opens

#### Scenario: Viewer
- **GIVEN** "desk" holds "View bookings" and "anna" booked "Laser cutter" Monday 13:00–14:00
- **WHEN** "desk" opens Monday
- **THEN** the booking shows "Anna Smith" and opens its details page

#### Scenario: Own booking of a viewer
- **GIVEN** "desk" holds "View bookings", is named "Dana Desk" and booked "Laser cutter" Monday 15:00–16:00
- **WHEN** "desk" opens Monday
- **THEN** the booking shows "Dana Desk" distinguishable as own booking

### Requirement: Book from the calendar
The resource name SHALL link to `/book?resource={id}` when the viewer may book the resource for themselves; otherwise it SHALL be plain text.

#### Scenario: Resource without access
- **GIVEN** "jdoe" has no booking access to "Laser cutter"
- **WHEN** "jdoe" opens the calendar
- **THEN** "Laser cutter" is shown without link

### Requirement: Select a time in the grid
In every row of a resource the viewer may book for themselves, the viewer SHALL select a time by clicking a slot or by dragging from a start slot to an end slot within the row. The selection SHALL follow the resource's slot grid, cover only free slots (open for the viewer, not ended, free instance of the resource), start within the booking horizon unless the viewer holds "Ignore booking horizon" and last at least the minimum duration from the start slot.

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

#### Scenario: Highlight shows the booked interval
- **GIVEN** "Laser cutter" with slot 30 and minimum duration 60 minutes is free Monday 13:00–14:00
- **WHEN** "jdoe" presses the slot 13:00
- **THEN** the slots 13:00 and 13:30 are marked as selected

#### Scenario: Minimum duration reaches a taken slot
- **GIVEN** "Laser cutter" with slot 30 and minimum duration 60 minutes is free Monday 13:30–14:00 and booked 14:00–15:00
- **WHEN** "jdoe" clicks the slot 13:30
- **THEN** nothing is selected

#### Scenario: No selection without access
- **GIVEN** "jdoe" has no booking access to "Laser cutter"
- **WHEN** "jdoe" clicks a free slot of "Laser cutter"
- **THEN** nothing is selected

#### Scenario: No selection beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes is free all day and it is Monday 09:00
- **WHEN** "jdoe" clicks the slot 13:00 on Tuesday next week
- **THEN** nothing is selected

#### Scenario: Selection ends beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and minimum duration 60 minutes is free all day and it is Monday 13:30
- **WHEN** "jdoe" clicks the slot 13:00 on Monday next week
- **THEN** the booking page opens with "Laser cutter", Monday next week 13:00–14:00

### Requirement: Check the selection on release
Releasing a selection SHALL check the interval with the booking rules (opening hours with end rule, conflicts) and open `/book?resource={id}&start={start}&end={end}`. If the check fails, the calendar SHALL stay open and say that the time cannot be booked.

#### Scenario: Valid selection opens the booking page
- **GIVEN** "Laser cutter" is free Monday 13:00–15:00 for "jdoe"
- **WHEN** "jdoe" selects 13:00–15:00 and releases
- **THEN** `/book?resource={id}&start=…T13:00&end=…T15:00` opens

#### Scenario: Interval rejected by the booking rules
- **GIVEN** "jdoe" selects free slots that span windows of two different opening hours of "Laser cutter"
- **WHEN** "jdoe" releases
- **THEN** the calendar stays open and says that the time cannot be booked

### Requirement: Localized calendar
All texts of the calendar SHALL be available in English and German. Times SHALL be local wall-clock times of the installation in the format of the UI language.

#### Scenario: German calendar
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/calendar`
- **THEN** all labels are German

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

### Requirement: Remembered view
The page SHALL store the view chosen with "Day" or "Week" on the device and show it when the calendar is opened without a view in the URL. Without a stored choice it SHALL show the week if the browser window is at least 960 CSS pixels wide and the day otherwise, and store this. A view in the URL SHALL be shown without being stored.

#### Scenario: First visit on a wide screen
- **GIVEN** a browser window 1280 CSS pixels wide without a stored view
- **WHEN** the user opens `/calendar`
- **THEN** the week view is shown and the URL contains `view=week`

#### Scenario: First visit on a phone
- **GIVEN** a browser window 400 CSS pixels wide without a stored view
- **WHEN** the user opens `/calendar`
- **THEN** the day view is shown

#### Scenario: Choice is kept
- **GIVEN** the user selected "Day" on a wide screen
- **WHEN** the user opens `/calendar` again later on the same device
- **THEN** the day view is shown

#### Scenario: Shared link
- **GIVEN** the stored view is "Day"
- **WHEN** the user opens a link with `view=week`
- **THEN** the week view is shown and the stored view stays "Day"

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

### Requirement: Coloured opening hours
For each schedule of a resource (default and role-specific) that has a colour, each row of the resource SHALL mark the schedule's effective open windows of the day in that colour, for every viewer; each slot SHALL name the coloured schedules open at that time on hover or focus. The calendar SHALL show a legend with name and colour of each coloured schedule in the shown days.

#### Scenario: Two coloured schedules
- **GIVEN** "Laser cutter" uses "Lab" (green, Monday 12:30–18:30) and, for role "Staff", "Staff hours" (blue, Monday 08:00–12:30)
- **WHEN** "jdoe" without role "Staff" opens Monday
- **THEN** the row "Laser cutter" is marked blue 08:00–12:30 and green 12:30–18:30, the legend shows "Lab" and "Staff hours", and the slot 13:00 names "Lab"

#### Scenario: Schedule without colour
- **GIVEN** "Prusa MK4" uses only "Building" without a colour
- **WHEN** the user opens the calendar
- **THEN** no opening hours are marked for "Prusa MK4" and "Building" is not in the legend

### Requirement: Buffers in the grid
The calendar SHALL mark the buffers before and after each booking in the row of the booking, distinguishable from bookings and free time. Slots that a booking of the viewer would only reach through a buffer SHALL NOT be free, unless the viewer holds "Ignore buffer times".

#### Scenario: Buffer after a booking
- **GIVEN** "Laser cutter" with 1 instance, buffer after 30, is booked Monday 13:00–14:00
- **WHEN** "jdoe" opens Monday
- **THEN** the row "Laser cutter" marks 14:00–14:30 as buffer
- **AND** the slot 14:00 is not free

### Requirement: Related entries
Pointing at or focusing an entry SHALL highlight every entry of the same booking, event or block in the shown days, so that the parts of an entry over several days or rows can be told apart from other entries.

#### Scenario: Booking over two days
- **GIVEN** "jdoe" booked "Prusa MK4" Monday 16:00 to Tuesday 10:00 and "asmith" booked it Monday 13:00–14:00
- **WHEN** the user opens the week view
- **AND** the user points at the booking on Monday
- **THEN** the booking is highlighted on Monday and Tuesday
- **AND** no other entry is highlighted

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
Each row SHALL show the uncancelled bookings and the blocks of the resource that overlap the day, each from start to end. Blocks SHALL show "Blocked" and their reason. Holders of "Manage blocks" SHALL open a block that belongs to no event in its form `/blocks/{id}`; for other viewers such a block SHALL NOT open. Blocks of events follow "Events in the grid".

#### Scenario: Cancelled booking
- **GIVEN** a cancelled booking of "Laser cutter" Monday 13:00–14:00
- **WHEN** the user opens Monday
- **THEN** no booking is shown for "Laser cutter" 13:00–14:00

#### Scenario: Block
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order"
- **WHEN** the user opens Monday
- **THEN** the row "Laser cutter" shows "Blocked: Out of order"

#### Scenario: Block without permission
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order" and "jdoe" holds no permission
- **WHEN** "jdoe" opens Monday
- **THEN** "Blocked: Out of order" is shown without a link

#### Scenario: Open a block
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order" and "desk" holds "Manage blocks"
- **WHEN** "desk" opens Monday and selects the block
- **THEN** the form of the block opens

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

### Requirement: Blocked members in the rows of their set
A blocked member SHALL be shown on the rows of its set like a block of one instance, with the block's reason and without the member name, because bookings are not bound to a member. A member blocked by overlapping blocks SHALL take one row at a time.

#### Scenario: Member blocked
- **GIVEN** the set "Prusa MK4" with 3 members and a block of the member "Prusa MK4 Right" Monday 13:00–15:00 with reason "Broken nozzle"
- **WHEN** the user opens Monday
- **THEN** one row of "Prusa MK4" shows "Blocked" with "Broken nozzle" and no row or entry names "Prusa MK4 Right"
