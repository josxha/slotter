## MODIFIED Requirements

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
The page SHALL offer to select one or more resource groups that have resources. Selecting groups SHALL limit the rows to the resources of the selected groups; without selection all resources SHALL be shown.

#### Scenario: Filter by group
- **GIVEN** "Prusa MK4" in group "3D printing" and "Laser cutter" in group "Laser"
- **WHEN** the user selects the group "Laser"
- **THEN** only the row "Laser cutter" is shown

### Requirement: Shown time range
The columns SHALL span the full hours from the earliest opening to the latest closing of the shown resources on that day, for the opening hours of any role, extended to every booking on that day. Periods outside the opening hours that apply to the viewer SHALL be marked as closed per row, and on today time before now SHALL be marked as past. Without opening hours and bookings the page SHALL say "No resource is open on this day."

#### Scenario: Range from opening hours
- **GIVEN** "Laser cutter" opens Monday 12:00–18:00 and "Prusa MK4" Monday 09:30–16:00
- **WHEN** the user opens Monday
- **THEN** the columns span 09:00–18:00 and "Laser cutter" is marked as closed 09:00–12:00

#### Scenario: Closed day
- **GIVEN** no resource opens on Sunday and no booking exists on Sunday
- **WHEN** the user opens Sunday
- **THEN** the page shows "No resource is open on this day."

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

### Requirement: Select a time in the grid
In every row of a resource the viewer may book for themselves, the viewer SHALL select a time by clicking a slot or by dragging from a start slot to an end slot within the row. The selection SHALL follow the resource's slot grid, cover only free slots (open for the viewer, not ended, free instance of the resource) and last at least the minimum duration from the start slot.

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

### Requirement: Live updates
An open calendar SHALL show changes to bookings, blocked times, resources, opening hours, roles and users made by any user of the instance within a few seconds, without reloading the page. It SHALL also update at least once a minute without changes, so that past time and ended slots stay current.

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
Bookings and blocked times of an event SHALL show the event name to every viewer, without the responsible user. Blocked times of an event SHALL be shown as blocked. Selecting such an entry SHALL open the event page if the viewer may view the event (see event-registration, "Viewing an event"); otherwise a booking SHALL open its details page if the viewer may open it (own booking or "View bookings") and other entries SHALL NOT open.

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
Each blocked instance SHALL be shown on a row that has no booking at that time, on a new row while the resource has fewer rows than instances, else on top of the row with the fewest blocked entries at that time. Blocked times SHALL NOT raise the number of rows above the number of instances; a booking kept during a blocked time SHALL stay visible on top of the blocked time.

#### Scenario: Booking kept during a full block
- **GIVEN** "Prusa MK4" with 5 instances has all instances blocked Monday 08:00–18:00 and a booking 13:00–14:00 was kept
- **WHEN** the user opens Monday
- **THEN** "Prusa MK4" has 5 rows with the blocked time, the booking is shown on top of one of them, and there is no free row

### Requirement: Coloured opening hours
For each schedule of a resource (default and role-specific) that has a colour, each row of the resource SHALL mark the schedule's effective open windows of the day in that colour, for every viewer; each slot SHALL name the coloured schedules open at that time on hover or focus. The calendar SHALL show a legend with name and colour of each coloured schedule in the shown days.

#### Scenario: Two coloured schedules
- **GIVEN** "Laser cutter" uses "Lab" (green, Monday 12:30–18:30) and, for role "Staff", "Staff hours" (blue, Monday 08:00–12:30)
- **WHEN** "jdoe" without role "Staff" opens Monday
- **THEN** the row "Laser cutter" is marked blue 08:00–12:30 and green 12:30–18:30, the legend shows "Lab" and "Staff hours", and the slot 12:00 names "Lab"

#### Scenario: Schedule without colour
- **GIVEN** "Prusa MK4" uses only "Building" without a colour
- **WHEN** the user opens the calendar
- **THEN** no opening hours are marked for "Prusa MK4" and "Building" is not in the legend

