# booking-ui Specification

## Purpose

Pages to book resources, view a booking, list one's own bookings, and cancel or change bookings.

## Requirements

### Requirement: Navigation entry and page access
Users holding "Book resources" or "Book for others" SHALL see the navigation entry "Book" leading to `/book`. Other users SHALL NOT see the entry and SHALL get "access denied" on `/book`.

#### Scenario: User without booking permission
- **GIVEN** a user who holds every permission but not "Book resources" and "Book for others"
- **WHEN** the user opens `/book`
- **THEN** the access denied page is shown
- **AND** the navigation has no "Book" entry

### Requirement: Resource selection
The booking page SHALL offer the resources the user the booking is for may book, with a group filter; selected groups limit the shown resources, the selected resource stays shown. Exactly one resource SHALL be selected; selecting another SHALL deselect the previous one. `/book?resource={id}` SHALL preselect it. The staff edit form SHALL list the resources and values the booking's user may use, or all with "Book without access", and the booking's resource.

#### Scenario: Only bookable resources
- **GIVEN** "jdoe" holds "Book resources" and has access to "Prusa MK4" but not to "Laser cutter"
- **WHEN** "jdoe" opens `/book`
- **THEN** "Prusa MK4" is offered and "Laser cutter" is not

#### Scenario: Group filter
- **GIVEN** "Prusa MK4" in group "3D printing" and "Laser cutter" in group "Laser"
- **WHEN** the user selects the group "Laser"
- **THEN** only "Laser cutter" is shown

#### Scenario: Values of the booking's user
- **GIVEN** value "Resin" is restricted to a role of "jdoe" that "assistant" does not have
- **WHEN** "assistant" edits a booking of "jdoe" for "Prusa MK4"
- **THEN** "Resin" is offered for "Material"

#### Scenario: Another resource replaces the selection
- **GIVEN** "Prusa MK4" is selected
- **WHEN** the user selects "Laser cutter"
- **THEN** only "Laser cutter" is selected

#### Scenario: Preselected resource
- **WHEN** the user opens `/book?resource=3`
- **THEN** the resource with id 3 is selected

### Requirement: Booking form fields
After the resource and its options (see Options after the resource), the page SHALL ask for the duration in steps of the slot grid, at least the minimum duration (both of the selected value with booking rules, if any, otherwise of the resource; for "any" of a group: the common slot grid and the shortest minimum duration of its resources). After the start time, it SHALL show a note and "send reminder", on by default.

#### Scenario: Required option
- **GIVEN** "Prusa MK4" with required option "Material"
- **WHEN** the user selects "Prusa MK4"
- **THEN** the page shows a required selection "Material" with the values the user may use

#### Scenario: Time choices follow the slot grid
- **GIVEN** "Prusa MK4" with slot length 30 is selected
- **WHEN** the user opens the start times (booking page) or the start selection (edit form)
- **THEN** only times every 30 minutes are offered

#### Scenario: Duration steps
- **GIVEN** "any" of "3D printing" is selected, with "Prusa MK4" (slot length 30) and "Prusa XL" (slot length 15)
- **WHEN** the user enters the duration
- **THEN** only multiples of 30 minutes are accepted

### Requirement: Booking attribute fields
The form SHALL show one field per booking attribute in configuration order: a text field, a checkbox (unchecked by default) or a selection without preselected choice. Required fields SHALL be marked.

#### Scenario: Terms checkbox
- **GIVEN** attribute "terms" of type `checkbox`, required, with a link
- **WHEN** the user opens the page
- **THEN** an unchecked, required checkbox "I accept the terms of use" with the link is shown

### Requirement: Live check and price
The edit form SHALL show the result of the rule and conflict check for the current input while staff edit it. The details step of the booking page SHALL show the duration, the price of the booking with its unit and the total price in the configured currency, and the result of the rule check for option values and attributes. Saving SHALL check again on the server; if the time was taken in the meantime, the page SHALL return to the start times without the taken time and without an error message.

#### Scenario: Conflict shown before saving
- **GIVEN** "Laser cutter" is booked Monday 13:00–14:00
- **WHEN** staff change another booking of "Laser cutter" to Monday 13:30–14:30 in the edit form
- **THEN** the form shows "Laser cutter is already booked 13:00–14:00" and the save button is disabled

#### Scenario: Taken in the meantime
- **GIVEN** the user selected "Laser cutter" Monday 13:00–14:00
- **WHEN** another user books it first and the user saves
- **THEN** Monday's start times are shown again without 13:00 and no error message is shown

#### Scenario: Day price in the details step
- **GIVEN** "Sewing machine" with price 20.00 per day is free Monday 12:00–18:00 for "jdoe"
- **WHEN** "jdoe" opens the booking page of "Sewing machine" for Monday 12:00–18:00
- **THEN** the details step shows the price "€20.00 / day"
- **AND** the details step shows the total "€5.00"

### Requirement: After saving
After a successful save the user SHALL be taken to the booking details page with a success message. If the user may not open the booking (see bookings, "View bookings permission"), the calendar SHALL open instead (see "Book for another user").

#### Scenario: Save
- **WHEN** "jdoe" saves a valid booking
- **THEN** the details page of the new booking is shown with "Booking saved"

### Requirement: Booking details page
`/bookings/{id}` SHALL show the user the booking is for, the booking user, the interval, the resource with option values and price, the total, the note, the booking attribute values, the reminder flag and the booking history. Users who may not see the booking (see bookings) SHALL get "not found".

#### Scenario: Foreign booking
- **GIVEN** a booking of "jdoe"
- **WHEN** "anna" opens its details page
- **THEN** "not found" is shown

### Requirement: Localized booking pages
All texts of the booking pages SHALL be available in English and German. Dates and times SHALL be shown as local wall-clock times of the installation.

#### Scenario: German page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/book`
- **THEN** all labels are German

### Requirement: Bookings page
`/bookings` SHALL list the current user's bookings that have not ended, sorted by start, and their event registrations (see event-registration-ui, "Registrations in my bookings"). Cancelled bookings SHALL be shown only with the filter "show cancelled". Holders of "View bookings" SHALL get a second view "All bookings" (see below). The navigation entry and the page title SHALL be "Bookings" for signed-in users; the view of the own bookings SHALL be "My bookings".

#### Scenario: Upcoming bookings
- **GIVEN** "jdoe" has bookings on Monday and Wednesday and one that ended yesterday
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the Monday and Wednesday bookings are listed in this order

#### Scenario: No tab for bookings made for others
- **GIVEN** "assistant" holds "Book for others" but not "View bookings"
- **WHEN** "assistant" opens `/bookings`
- **THEN** only the bookings for "assistant" are listed and there is no view "All bookings"

#### Scenario: Navigation entry and title
- **GIVEN** a user who holds no permission
- **WHEN** the user opens `/bookings`
- **THEN** the navigation entry and the page title read "Bookings" (German "Buchungen")

### Requirement: Cancel and edit from the details page
The details page SHALL show "Cancel" with a confirmation dialog (stating the deadline for own bookings) and "Edit", opening the booking form at `/bookings/{id}/edit`, only when the user may cancel or change the booking.

#### Scenario: Own booking
- **GIVEN** "jdoe" opens the details of an own booking within the cancellation deadline
- **THEN** "Cancel" is shown and "Edit" is not

#### Scenario: Own booking of staff
- **GIVEN** "assistant" holds "Book for others"
- **AND** a booking of "assistant"
- **WHEN** "assistant" opens its details page
- **THEN** "Edit" is shown

### Requirement: All bookings
The view "All bookings" SHALL list bookings of all users with interval, resources, user the booking is for, booking user, total and status. Filters: period (default: from today, open end), resource, text search on username, email and full name, and "show cancelled". The list SHALL be sorted by start and paged.

#### Scenario: Filter by resource
- **GIVEN** "desk" holds "View bookings"; bookings exist for "Laser cutter" and "Prusa MK4"
- **WHEN** "desk" filters by "Laser cutter"
- **THEN** only bookings with "Laser cutter" are listed

### Requirement: History on the details page
The details page SHALL list the history entries newest first, each with time, acting user and a summary ("note and interval changed"). Selecting a change entry SHALL show each changed field as lines: unchanged lines plain, removed lines marked with "−", added lines marked with "+"; removed and added lines SHALL be distinguishable not only by the sign. Multi-line notes SHALL be compared line by line; resources and attributes SHALL use one line per item.

#### Scenario: Show a note change
- **GIVEN** a history entry where the note changed from "PLA\nRoom 2" to "PETG\nRoom 2"
- **WHEN** the user selects the entry
- **THEN** "− PLA" is shown as removed, "+ PETG" as added and "Room 2" plain

### Requirement: Day selection
After the duration, the page SHALL show the days of a month, starting with the current month. Days with at least one free start time SHALL be selectable; past days and days without free start time SHALL be disabled. The user SHALL move between months. If the shown month has no free start time, the page SHALL say so.

#### Scenario: Fully booked day
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 12:00–18:00 and opening hours are Monday 12:00–18:00
- **WHEN** the user selects "Laser cutter" and 1 hour
- **THEN** Monday is disabled in the calendar

### Requirement: Start times
After a day is selected, the page SHALL show every free start time of that day on the common slot grid as "start–end", end = start + duration. A start time SHALL be free if, for the selected resource, or for "any" of a group at least one of its resources, a booking for the user with this interval passes the rules of the resource (booking access, opening hours with end rule, minimum duration, start not in the past) and the conflict check.

#### Scenario: Start times around a booking
- **GIVEN** "Laser cutter" (slot 30, 1 instance) opens Monday 12:00–18:00 with end rule "within opening hours" and is booked 14:00–15:00
- **WHEN** the user selects 1 hour and Monday
- **THEN** the start times are 12:00, 12:30, 13:00, 15:00, 15:30, 16:00, 16:30 and 17:00

#### Scenario: One free resource of a group is enough
- **GIVEN** "Prusa MK4" is booked Monday 14:00–15:00 and "Prusa XL" is free all day; both in "3D printing", slot 30, open 12:00–18:00
- **WHEN** the user selects "any" of "3D printing", 1 hour and Monday
- **THEN** 14:00 is offered

### Requirement: Staff edit form
`/bookings/{id}/edit` SHALL keep the form with date, start and end on the slot grid, option values, note, attributes and reminder, so that staff can set exact times and extend running bookings.

#### Scenario: Extend a running booking
- **GIVEN** a running booking of "jdoe" 13:00–15:00
- **WHEN** "assistant" sets the end to 16:00 in the edit form
- **THEN** the form shows the check result and the new price

### Requirement: Any of a group
For each selected group with at least two resources the user the booking is for may book, the booking page SHALL offer the choice "any" together with the group's resources. Selecting it SHALL deselect a selected resource, and selecting a resource SHALL deselect it.

#### Scenario: Any chip for a selected group
- **GIVEN** "Prusa MK4", "Prusa XL" and "Bambu X1" in group "3D printing"; "jdoe" has access to "Prusa MK4" and "Prusa XL" only
- **WHEN** "jdoe" selects the group "3D printing"
- **THEN** "any" is offered together with "Prusa MK4" and "Prusa XL"

#### Scenario: Any deselects single resources of the group
- **GIVEN** "Prusa MK4" is selected
- **WHEN** the user selects "any" of "3D printing"
- **THEN** "Prusa MK4" is no longer selected

#### Scenario: Single resource deselects any
- **GIVEN** "any" of "3D printing" is selected
- **WHEN** the user selects "Prusa MK4"
- **THEN** "any" of "3D printing" is no longer selected

#### Scenario: No any with one resource
- **GIVEN** "jdoe" may book only one resource of group "Laser"
- **WHEN** "jdoe" selects the group "Laser"
- **THEN** no "any" is offered for "Laser"

### Requirement: Resource choice
For "any" of a group, the page SHALL show after the start time the resources of the group that are free for the chosen interval, sorted by name with their price and its unit, the first preselected. Option values, details and price SHALL then follow for the chosen resource. The booking SHALL contain the chosen resource. If no resource of the group is free any more when the start time is selected, the page SHALL return to the start times of the day without a message.

#### Scenario: Only free resources
- **GIVEN** "Prusa MK4" is booked Monday 14:00–15:00 and "Prusa XL" is free
- **WHEN** the user with "any" of "3D printing" selects Monday 14:00–15:00
- **THEN** only "Prusa XL" is offered and preselected

#### Scenario: Booking stores the chosen resource
- **GIVEN** "Prusa MK4" and "Prusa XL" are free Monday 12:00–13:00
- **WHEN** the user with "any" of "3D printing" chooses "Prusa XL" and saves
- **THEN** the booking contains "Prusa XL"

#### Scenario: Taken meanwhile
- **GIVEN** 14:00 is offered for "any" of "3D printing", then both printers are booked 14:00–15:00 by others
- **WHEN** the user selects 14:00
- **THEN** no resource choice is shown and 14:00 is no longer offered

### Requirement: Blocks on the booking page
For the selected resource, or each resource of a selected "any" of a group, the booking page SHALL show the blocks that overlap the shown month and block all instances of the resource, with period ("until further notice" if open) and reason. A block of only some instances SHALL NOT be shown, as a booking takes one instance. Start times and days SHALL be free only where no block takes the last instance (see bookings).

#### Scenario: Broken machine
- **GIVEN** "Laser cutter" is blocked from Monday 08:00 without end with reason "Out of order"
- **WHEN** "jdoe" selects "Laser cutter"
- **THEN** the page shows "Laser cutter blocked from Monday 08:00 until further notice: Out of order" and no day from Monday on is selectable

#### Scenario: One of two printers blocked
- **GIVEN** "Prusa MK4" with 2 instances has a block with 1 instance Monday 08:00–18:00 with reason "Maintenance"
- **WHEN** "jdoe" selects "Prusa MK4"
- **THEN** no note about a block is shown and Monday is selectable

### Requirement: Preselected interval
`/book?resource={id}&start={start}&end={end}` (local times, ISO 8601) SHALL preselect the resource, the duration end − start, the day and the start time, and show the details step. If the interval is not a free start time for this duration (see Start times), the page SHALL show the start times of that day with this duration instead, without error message. Invalid or past values SHALL be ignored.

#### Scenario: Free interval
- **GIVEN** "Laser cutter" is free Monday 13:00–15:00 for "jdoe"
- **WHEN** "jdoe" opens `/book?resource=3&start=2026-03-02T13:00&end=2026-03-02T15:00`
- **THEN** the details step for "Laser cutter", Monday 13:00–15:00 is shown

#### Scenario: Taken in the meantime
- **GIVEN** "Laser cutter" was booked Monday 13:00–14:00 after the link was created
- **WHEN** "jdoe" opens the link for 13:00–15:00
- **THEN** the start times of Monday for 2 hours are shown without 13:00

### Requirement: Event bookings on booking pages
Booking lists and the booking details page SHALL show "Event" and the event name in place of the user the booking is for for bookings of events; for holders of "Manage events" the name SHALL link to the event. "My bookings" SHALL NOT list bookings of events. The details page SHALL NOT offer "Cancel" or "Edit" for them.

#### Scenario: My bookings of the responsible user
- **GIVEN** "assistant" is responsible for the event "Laser cutter introduction" that uses "Laser cutter"
- **WHEN** "assistant" opens `/bookings`
- **THEN** no booking of "Laser cutter" is listed

#### Scenario: Event booking in all bookings
- **GIVEN** "desk" holds "View bookings" and the event "Laser cutter introduction" uses "Laser cutter"
- **WHEN** "desk" opens "All bookings"
- **THEN** the booking of "Laser cutter" shows "Event: Laser cutter introduction" and no user

#### Scenario: Details of an event booking
- **GIVEN** "desk" holds "View bookings" and the event "Laser cutter introduction" uses "Laser cutter"
- **WHEN** "desk" opens the details page of the event's booking
- **THEN** the page shows "Event: Laser cutter introduction" without "Cancel" or "Edit"

### Requirement: Book for another user
For holders of "Book for others" and administrators, the booking page SHALL show a required field "Book for" that searches active users, and a button "For me" that fills in the signed-in user. The resources and later steps SHALL be shown only after a user is chosen. Choosing a user SHALL restart the booking at the resources and offer what may be booked for that user. The booking SHALL be saved for that user.

#### Scenario: Staff book for a member
- **GIVEN** "assistant" holds "Book resources" and "Book for others", and "Laser cutter" is bookable only by role "Laser", which "jdoe" holds and "assistant" does not
- **WHEN** "assistant" chooses "jdoe" in "Book for"
- **THEN** "Laser cutter" is offered with the start times of the opening hours that apply to "jdoe", and the saved booking is for "jdoe"

#### Scenario: Book without access
- **GIVEN** "assistant" holds "Book for others" and "Book without access"
- **WHEN** "assistant" chooses "jdoe" in "Book for"
- **THEN** all resources are offered, including those "jdoe" has no access to

#### Scenario: Deactivated users are not offered
- **GIVEN** the account of "bsmith" is deactivated
- **WHEN** "assistant" searches "bsmith" in "Book for"
- **THEN** "bsmith" is not offered, and a new booking for "bsmith" is rejected

#### Scenario: Calendar after saving without view bookings
- **GIVEN** "assistant" holds "Book for others" but not "View bookings"
- **WHEN** "assistant" saves a booking for "jdoe"
- **THEN** the calendar opens instead of the booking

#### Scenario: User required first
- **GIVEN** "assistant" holds "Book resources" and "Book for others"
- **WHEN** "assistant" opens `/book`
- **THEN** only "Book for" and "For me" are shown, and the resources appear after "assistant" chooses a user or selects "For me"

#### Scenario: From the calendar
- **GIVEN** "assistant" holds "Book for others" and opens `/book?resource=3&start=2027-01-04T10:00&end=2027-01-04T11:00` from the calendar
- **WHEN** "assistant" chooses "jdoe" in "Book for"
- **THEN** before the choice only "Book for", "For me" and a hint to choose the user are shown, and after it resource 3 and the time are preselected if "jdoe" may book them

#### Scenario: Without book for others
- **GIVEN** "jdoe" holds "Book resources" but not "Book for others"
- **WHEN** "jdoe" opens `/book`
- **THEN** no "Book for" field is shown

### Requirement: Warnings for overridden rules
For holders of "Ignore buffer times", "Ignore minimum duration" or "Ignore booking horizon", the booking page SHALL also offer start times and durations that only violate these rules, and the details step SHALL show the warnings before saving.

#### Scenario: Duration below the minimum
- **GIVEN** "Embroidery machine" with minimum duration 120 and "assistant" holds "Ignore minimum duration"
- **WHEN** "assistant" selects "Embroidery machine" and 1 hour on `/book`
- **THEN** start times are offered
- **AND** the details step shows the warning "shorter than the minimum duration"

#### Scenario: Start beyond the horizon with warning
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00; "assistant" holds "Book resources" and "Ignore booking horizon"
- **WHEN** "assistant" selects "Laser cutter", 1 hour and Tuesday next week on `/book`
- **THEN** the details step shows the warning "can be booked at most 7 days ahead"

### Requirement: Payment status on booking pages
The details page and the views "My bookings" and "All bookings" SHALL show the payment status, with the budget for "paid via <budget>" and the open amount for "not paid". The details page SHALL list the payments with source and amount and offer "Mark as paid" (with "Payment details") or "Mark as not paid" to holders of "Book for others" for bookings not charged to a budget. "All bookings" SHALL filter by: all, paid, not paid, paid via a budget, paid from the wallet.

#### Scenario: Filter not paid
- **GIVEN** "desk" holds "View bookings"; one booking with total 12.00 is paid and one is not
- **WHEN** "desk" filters "All bookings" by "not paid"
- **THEN** only the unpaid booking is listed

#### Scenario: Payment status of an own booking
- **GIVEN** "jdoe" has a paid booking
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the booking shows "paid"

#### Scenario: Filter charged bookings
- **GIVEN** "desk" holds "View bookings"; one booking is charged to "Drone prototype" and one is not paid
- **WHEN** "desk" filters "All bookings" by "paid via a budget"
- **THEN** only the charged booking is listed with "paid via Drone prototype"

#### Scenario: Open amount after the wallet
- **GIVEN** "desk" holds "View bookings"; one booking with total 12.00 has 8.00 from the wallet and one is paid
- **WHEN** "desk" filters "All bookings" by "not paid"
- **THEN** only the first booking is listed with 4.00 open

### Requirement: Booking ID and interval in lists
The view "All bookings" SHALL show the ID of each booking; "My bookings" SHALL NOT show it. The booking details page SHALL show the ID to every user who may open it. The text search of "All bookings" SHALL also find a booking by its ID. Both views SHALL show each interval as date, start time and end time in the short format of the UI language, e.g. "14.01.2030 09:00–11:00" in German, and with the end date if the booking ends on a later day, e.g. "14.01.2030 09:00 – 15.01.2030 11:00".

#### Scenario: No ID in my bookings
- **GIVEN** "jdoe" has a booking with ID 42
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the booking does not show its ID

#### Scenario: ID in all bookings
- **GIVEN** "desk" holds "View bookings" and bookings with ID 42 and 43 exist
- **WHEN** "desk" opens "All bookings"
- **THEN** the bookings show the IDs 42 and 43

#### Scenario: ID on the details page
- **GIVEN** "jdoe" has a booking with ID 42
- **WHEN** "jdoe" opens its details page
- **THEN** the details page shows the ID 42

#### Scenario: Search by ID
- **GIVEN** "desk" holds "View bookings" and bookings with ID 42 and 43 exist
- **WHEN** "desk" searches "42" in "All bookings"
- **THEN** only the booking with ID 42 is listed

#### Scenario: Interval on one day
- **GIVEN** the UI language is German
- **AND** "jdoe" has a booking Monday 14 January 2030 09:00–11:00
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the booking shows "14.01.2030 09:00–11:00"

#### Scenario: Interval over two days
- **GIVEN** the UI language is German
- **AND** "jdoe" has a booking from Monday 14 January 2030 09:00 to Tuesday 15 January 2030 11:00
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the booking shows "14.01.2030 09:00 – 15.01.2030 11:00"

### Requirement: Start times over several days
A start time whose end lies on a later day SHALL show the end with abbreviated weekday and date without year, e.g. "09:00 – Mi. 16.01. 09:00" in German. Start times that end on the same day SHALL show only the times, without spaces around the dash; an end with a date SHALL be set off by spaces around the dash, as in the lists.

#### Scenario: Two-day lending
- **GIVEN** the UI language is German
- **AND** "Camera" (slot 60) is open around the clock
- **WHEN** the user selects "Camera", 48 hours and Monday 14 January 2030
- **THEN** the start time 09:00 reads "09:00 – Mi. 16.01. 09:00"

### Requirement: Notices on the booking page
Blocks and events shown on the booking page (see "Blocks on the booking page") SHALL be shown as information. A notice SHALL be shown as a warning only while the selected start time and duration overlap it and it concerns the resource of the booking: the selected resource or, with "any" of a group, the resource chosen for the booking. Notices of the other resources of the group, and all notices of the group before a resource is chosen, SHALL stay information.

#### Scenario: Notice without conflict
- **GIVEN** "Laser cutter" is blocked Tuesday 08:00–18:00 with reason "Maintenance"
- **WHEN** "jdoe" selects "Laser cutter", 1 hour, Monday and 13:00
- **THEN** the note about the block is shown as information

#### Scenario: Blocked resource of the group not chosen
- **GIVEN** "Prusa MK4" is blocked Monday 13:00–14:00 with reason "Maintenance" and "Prusa XL" is free
- **WHEN** the user with "any" of "3D printing" selects Monday 13:00–14:00
- **THEN** only "Prusa XL" is offered and preselected
- **AND** the note about the block is shown as information

### Requirement: Options after the resource
After the resource, the page SHALL ask for one value per assigned option, with the values the user may use, before the duration; an option that is not required SHALL also offer "none". The options SHALL NOT be asked again after the start time. Choosing another value of an option with booking rules SHALL reset the duration and the later steps. The details step SHALL show the chosen values.

#### Scenario: Booking type before the duration
- **GIVEN** "Sewing machine" with the option "Booking type" with the values "On site" and "Lending"
- **WHEN** "jdoe" selects "Sewing machine" on `/book`
- **THEN** the page asks for "Booking type" before the duration

#### Scenario: Day steps for lending
- **GIVEN** the same resource with slot length 1 hour and "Lending" with slot length 1 day
- **WHEN** "jdoe" selects "Sewing machine" and "Lending"
- **THEN** only durations of whole days are accepted

#### Scenario: Lending starts at a start time of the resource
- **GIVEN** the same resource, "Lab" open Monday to Friday 12:00–18:00 and "Lending" with end rule "end in a later opening window"
- **WHEN** "jdoe" selects "Sewing machine", "Lending", 1 day and Monday
- **THEN** the start times are 13:00, 14:00, 15:00, 16:00 and 17:00

#### Scenario: Preselected interval with booking type
- **GIVEN** "Sewing machine" is free Monday 14:00 to Tuesday 14:00 for "jdoe"
- **WHEN** "jdoe" opens `/book?resource=7&start=2026-03-02T14:00&end=2026-03-03T14:00`
- **AND** "jdoe" selects the value "Lending"
- **THEN** the details step for "Sewing machine", Monday 14:00 to Tuesday 14:00 is shown

### Requirement: Options for any of a group
For "any" of a group, the page SHALL ask after the group for the options that every resource of the group has; the other options of the chosen resource SHALL follow the resource choice (see Resource choice). Values with booking rules SHALL only be offered for an option that every resource of the group has.

#### Scenario: All sewing machines lend
- **GIVEN** "Sewing machine 1" and "Sewing machine 2" in "Sewing" both have "Booking type"
- **WHEN** "jdoe" selects "any" of "Sewing"
- **THEN** the page asks for "Booking type" before the duration

#### Scenario: Group with mixed options
- **GIVEN** "Sewing machine 1" has "Booking type" and "Sewing machine 2" has no option
- **WHEN** "jdoe" selects "any" of "Sewing"
- **THEN** the page asks for the duration without asking for "Booking type"

### Requirement: Duration in days
If the duration step is a whole number of days, the page SHALL ask for the duration in days; otherwise in hours.

#### Scenario: Duration in days
- **GIVEN** "Sewing machine" with "Lending" with slot length 1 day
- **WHEN** "jdoe" selects "Sewing machine" and "Lending"
- **THEN** the page asks for the duration in days

### Requirement: Payment choice on the booking page
If the total is above 0 and the user the booking is for may charge at least one budget for its time, the details step SHALL ask for the required "Payment", without a preselected choice: "Manual" (paid outside Slotter) or one of these budgets with its remaining amount. With a budget chosen, it SHALL ask for "Purpose" (see budgets, "Purpose of a charge"). Without such a budget the payment is manual without asking. "Use wallet balance" applies to manual payment only (see "Use wallet balance").

#### Scenario: Charge a booking
- **GIVEN** "jdoe" is a member of "Drone prototype" with 400.00 remaining and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" chooses "Drone prototype" in "Payment", enters the purpose "Print prototype" and saves
- **THEN** the details page of the booking shows "paid via Drone prototype" and "Print prototype"

#### Scenario: Pay yourself
- **GIVEN** "jdoe" is a member of "Drone prototype"
- **WHEN** "jdoe" chooses "Manual" in "Payment" for a booking with total 12.00 and saves
- **THEN** the details page of the booking shows "not paid"

#### Scenario: No budget available
- **GIVEN** "anna" belongs to no budget
- **WHEN** "anna" reaches the details step of a booking with total 12.00
- **THEN** no "Payment" field is shown

### Requirement: Budgets with too little left
A budget whose remaining amount is below the booking's total and that may not be overdrawn SHALL be listed in "Payment" but SHALL NOT be selectable, with "no budget left" if nothing remains, otherwise "only <amount> left".

#### Scenario: Budget used up
- **GIVEN** "jdoe" is a member of "Drone prototype", which has 0.00 remaining, runs until next month and may not be overdrawn
- **WHEN** "jdoe" reaches the details step of a booking with total 12.00
- **THEN** "Payment" lists "Drone prototype" with "no budget left" and it cannot be chosen

### Requirement: Budget in the staff edit form
`/bookings/{id}/edit` SHALL offer "Payment" ("Manual" and the budgets the booking's user may charge for its time, plus the current budget), "Purpose" and "Use wallet balance" with the balance of the booking's user, so that staff can set, change or remove the charge or the payment from the wallet. The live check SHALL include the budget.

#### Scenario: Remove a charge
- **GIVEN** a booking of "jdoe" charged to "Drone prototype"
- **WHEN** "assistant" chooses "Manual" in "Payment" in the edit form and saves
- **THEN** the booking is no longer charged and shows "not paid"

### Requirement: Start times within the booking horizon
The booking page SHALL offer only start times within the booking horizon of the selected resource (see bookings, "Start within the booking horizon") and SHALL say how far ahead and until when bookings can start, except for holders of "Ignore booking horizon". For "any" of a group, a start time SHALL be offered if one resource of the group allows it.

#### Scenario: Horizon shown on the booking page
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00
- **WHEN** "jdoe" selects "Laser cutter" and 1 hour on `/book`
- **THEN** the page says that bookings can start at most 7 days ahead

#### Scenario: Last day of the horizon
- **GIVEN** "Laser cutter" with slot length 60 and booking horizon 10080 minutes and it is Monday 15:00
- **WHEN** "jdoe" selects "Laser cutter", 1 hour and Monday next week on `/book`
- **THEN** the latest start time offered is 15:00

### Requirement: No members on the booking page
The booking page and the staff edit form SHALL NOT offer members (see resources, "Members are not bookable").

#### Scenario: Members not offered
- **GIVEN** the set "Prusa MK4" with the member "Prusa MK4 Left"
- **WHEN** "jdoe" opens `/book`
- **THEN** "Prusa MK4" is offered and "Prusa MK4 Left" is not

### Requirement: Blocked members on the booking page
For a selected set, the booking page SHALL show the blocks of its members that overlap the shown month as a note with the member name, period ("until further notice" if open) and reason. Days and start times SHALL stay free while another instance is free.

#### Scenario: Member blocked
- **GIVEN** the set "Prusa MK4" with the members "Prusa MK4 Left" and "Prusa MK4 Right" and a block of "Prusa MK4 Right" Monday 08:00–18:00 with reason "Broken nozzle"
- **WHEN** "jdoe" selects "Prusa MK4"
- **THEN** the page shows "Prusa MK4 Right blocked Monday 08:00–18:00: Broken nozzle" and Monday is selectable

### Requirement: Use wallet balance
If the total is above 0, the payment is manual and the wallet balance of the user the booking is for is above 0, the details step SHALL offer "Use wallet balance (<balance>)", off by default. When on, it SHALL show the amount paid from the wallet and the rest left for manual payment, e.g. "8.00 from wallet, 4.00 to pay". With a budget chosen it SHALL NOT be shown.

#### Scenario: Wallet covers the total
- **GIVEN** "jdoe" belongs to no budget, the wallet of "jdoe" has balance 20.00 and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" turns on "Use wallet balance" and saves
- **THEN** the details page of the booking shows "paid" and a payment of 12.00 from the wallet

#### Scenario: Balance below the total
- **GIVEN** the wallet of "jdoe" has balance 8.00
- **WHEN** "jdoe" turns on "Use wallet balance" for a booking with total 12.00
- **THEN** the details step shows "8.00 from wallet, 4.00 to pay"

#### Scenario: Not with a budget
- **GIVEN** "jdoe" is a member of "Drone prototype" and the wallet of "jdoe" has balance 20.00
- **WHEN** "jdoe" chooses "Drone prototype" in "Payment"
- **THEN** "Use wallet balance" is not shown

### Requirement: Pay a booking later from the wallet
The details page of a booking that is not cancelled, "not paid" and not charged to a budget SHALL offer "Pay from wallet" with the amount it pays to the user it is for, if the wallet balance is above 0. Holders of "Manage wallets" SHALL get "Refund to wallet" on cancelled bookings with manual payments (see wallets, "Refund of manual payments"), with confirmation.

#### Scenario: Pay from the details page
- **GIVEN** "jdoe" has a booking with total 12.00 that is "not paid" and the wallet has balance 20.00
- **WHEN** "jdoe" opens the booking's details page and selects "Pay from wallet"
- **THEN** the details page shows "paid" and a payment of 12.00 from the wallet
