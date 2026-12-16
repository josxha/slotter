## MODIFIED Requirements

### Requirement: Navigation entry and page access
Users holding "Book resources" SHALL see the navigation entry "Book" leading to `/book`. Other users, also holders of only "Book for others", SHALL NOT see the entry and SHALL get "access denied" on `/book`.

#### Scenario: User without booking permission
- **GIVEN** "max" holds "Book for others" but not "Book resources"
- **WHEN** "max" opens `/book`
- **THEN** the access denied page is shown and the navigation has no "Book" entry

### Requirement: Booking form fields
After resources, the page SHALL ask for the duration in hours in steps of the common slot grid, at least the longest minimum duration of the selected resources. After the start time, it SHALL show a selection per assigned option with the values the user may use, a note and "send reminder", on by default.

#### Scenario: Required option
- **GIVEN** "Prusa MK4" with required option "Material"
- **WHEN** the user selects "Prusa MK4" and a start time
- **THEN** the page shows a required selection "Material" with the values the user may use

#### Scenario: Time choices follow the slot grid
- **GIVEN** "Prusa MK4" with slot length 30 and "Laser cutter" with slot length 15 are selected
- **WHEN** the user opens the start times (booking page) or the start selection (edit form)
- **THEN** only times on both grids (every 30 minutes) are offered

#### Scenario: Duration steps
- **GIVEN** "Prusa MK4" with slot length 30 and "Laser cutter" with slot length 15 are selected
- **WHEN** the user enters the duration
- **THEN** only multiples of 30 minutes are accepted

### Requirement: After saving
After a successful save the user SHALL be taken to the booking details page with a success message. If the user may not open the booking (see bookings, "View bookings permission"), the calendar SHALL open instead (see "Book for another user").

#### Scenario: Save
- **WHEN** "jdoe" saves a valid booking
- **THEN** the details page of the new booking is shown with "Booking saved"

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

