# bookings Specification

## Purpose

Booking one or more resources for one interval: rules, instance limit, price, cancellation, changes by staff, and what happens when resources, options or accounts are deleted.

## Requirements

### Requirement: Booking data
A booking SHALL have the user it is for, the booking user, a start and an end (local wall-clock times, start inclusive, end exclusive), an optional note (at most 2000 characters), the values of the booking attributes (see booking-attributes), the time of creation and one or more booked resources, each at most once. Each booked resource SHALL have the selected option values. All booked resources SHALL share the interval.

#### Scenario: Two resources in one booking
- **WHEN** "jdoe" books "Prusa MK4" with "Material: PLA" and "Laser cutter" for Monday 13:00–14:00
- **THEN** one booking exists for "jdoe" with both resources, "PLA" on "Prusa MK4" and no value on "Laser cutter"

#### Scenario: Same resource twice
- **WHEN** a booking lists "Prusa MK4" twice
- **THEN** the booking is rejected with the message that the resource is selected twice

#### Scenario: Note too long
- **WHEN** a booking is saved with a note of 2001 characters
- **THEN** the booking is rejected with a message at the note

### Requirement: Rules checked when booking
Creating a booking SHALL check every booked resource with the resource rule check (access, self-booking, booking for others, slot boundary, minimum duration, opening hours, options) for the booking user and the user the booking is for. If any resource violates a rule, nothing SHALL be saved and every violation SHALL be reported with the resource name.

#### Scenario: One resource violates a rule
- **GIVEN** "jdoe" has access to "Prusa MK4" but not to "Laser cutter"
- **WHEN** "jdoe" books both for Monday 13:00–14:00
- **THEN** no booking is saved and "Laser cutter: no permission for this resource" is reported

### Requirement: Start not in the past
A booking SHALL be rejected if the slot that begins at its start has already ended at the current local time of the installation. The running slot SHALL be bookable. With several resources, the shortest slot length SHALL apply.

#### Scenario: Start in an ended slot
- **GIVEN** "Laser cutter" has 30-minute slots and it is Monday 13:40
- **WHEN** "jdoe" books Monday 13:00–14:00
- **THEN** the booking is rejected with "start is in the past"

#### Scenario: Running slot
- **GIVEN** "Laser cutter" has 30-minute slots and it is Monday 13:40
- **WHEN** "jdoe" books Monday 13:30–14:00
- **THEN** the booking is saved

### Requirement: Instances limit concurrent bookings
At every moment of the interval, the number of bookings of a resource that overlap it, including the new one, plus the instances blocked by blocked times (see blocked-times) SHALL NOT exceed the resource's number of instances. Two intervals SHALL overlap if each starts before the other ends; adjacent bookings SHALL NOT overlap. A violation SHALL name the resource and the time range of the conflicting bookings, or the period and reason of the blocked time.

#### Scenario: Resource already booked
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 13:00–14:00
- **WHEN** "anna" books it Monday 13:30–14:30
- **THEN** the booking is rejected with "Laser cutter is already booked 13:00–14:00"

#### Scenario: Adjacent booking
- **GIVEN** the same booking
- **WHEN** "anna" books "Laser cutter" Monday 14:00–15:00
- **THEN** the booking is saved

#### Scenario: Second instance free
- **GIVEN** "Prusa MK4" with 2 instances is booked once Monday 13:00–14:00
- **WHEN** "anna" books it Monday 13:00–14:00
- **THEN** the booking is saved

#### Scenario: Instances full at one moment
- **GIVEN** "Prusa MK4" with 2 instances is booked 13:00–14:00 and 13:30–15:00
- **WHEN** "anna" books it 13:45–14:15
- **THEN** the booking is rejected

#### Scenario: Instances free at every moment
- **GIVEN** "Prusa MK4" with 2 instances is booked 13:00–14:00 and 14:00–15:00
- **WHEN** "anna" books it 13:30–14:30
- **THEN** the booking is saved

#### Scenario: Booking and blocked instance
- **GIVEN** "Prusa MK4" with 2 instances is booked 13:00–14:00 and 1 instance is blocked Monday 08:00–18:00 with reason "Maintenance"
- **WHEN** "anna" books it 13:30–14:30
- **THEN** the booking is rejected with "Prusa MK4 is blocked Monday 08:00–18:00: Maintenance"

#### Scenario: Concurrent requests for the last instance
- **GIVEN** "Laser cutter" with 1 instance is free Monday 13:00–14:00
- **WHEN** "jdoe" and "anna" save a booking for that interval at the same time
- **THEN** exactly one booking is saved and the other request reports the conflict

### Requirement: Price of a booking
For each booked resource the system SHALL store the price per hour (resource rules: resource price and selected values) and the name and price of each selected value at the time of booking. The price of a booked resource SHALL be its price per hour times the duration in hours, rounded to 2 decimals; the total SHALL be the sum. Later price changes SHALL NOT change stored bookings.

#### Scenario: Price with material
- **GIVEN** "Prusa MK4" with price 1.00 and "PLA" 0.50 (adds)
- **WHEN** "jdoe" books it with "PLA" for 90 minutes
- **THEN** the booking shows 1.50 per hour and 2.25 in total

#### Scenario: Price changed later
- **GIVEN** the same booking
- **WHEN** an administrator changes the price of "PLA" to 0.80
- **THEN** the booking still shows 2.25

### Requirement: Booking events
The system SHALL record event "booking created" in the event log with the booking user, the user the booking is for, the resource names and the interval.

#### Scenario: Log a booking for oneself
- **WHEN** "jdoe" books "Laser cutter" Monday 13:00–14:00
- **THEN** the event log contains an entry naming "jdoe", "Laser cutter" and the interval

### Requirement: Bookings of deleted resources and options
Deleting a resource SHALL delete every booking item of that resource and every booking that has no item left. For bookings that have not ended and are not cancelled, the user SHALL get the cancellation email if the booking was deleted, otherwise the change email, and the system SHALL record "booking cancelled" or "booking changed". Deleting an option or value SHALL keep bookings with the stored value name and price.

#### Scenario: Resource of a two-resource booking deleted
- **GIVEN** an upcoming booking of "anna" with "Prusa MK4" and "Laser cutter"
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking still exists with "Prusa MK4" only and "anna" gets the change email

#### Scenario: Upcoming single-resource booking deleted
- **GIVEN** an upcoming booking of "jdoe" with "Laser cutter" only
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking no longer exists and "jdoe" gets the cancellation email

#### Scenario: Value deleted
- **GIVEN** a booking with "Material: PETG"
- **WHEN** the value "PETG" is removed from "Material"
- **THEN** the booking still shows "PETG" with its stored price

### Requirement: Bookings of deleted accounts
When an account is deleted, its bookings that have not started SHALL be deleted. With "delete owned data", the system SHALL delete all bookings for that user. With "keep owned data", started and past bookings SHALL remain anonymized: without user, note, attribute values and history, showing "deleted user". Bookings the deleted user made for others SHALL remain without a booking user. Bookings of events SHALL always remain.

#### Scenario: Keep bookings
- **GIVEN** "ben" has a past booking for "Laser cutter" with note "PLA"
- **WHEN** an administrator deletes "ben" and keeps owned data
- **THEN** the booking still exists for "Laser cutter", shows "deleted user" and has no note and no history

#### Scenario: Upcoming booking
- **GIVEN** "ben" has a booking for "Laser cutter" tomorrow
- **WHEN** an administrator deletes "ben" and keeps owned data
- **THEN** the booking no longer exists and "Laser cutter" is free

#### Scenario: Delete bookings
- **GIVEN** the same booking
- **WHEN** an administrator deletes "ben" and deletes owned data
- **THEN** the booking no longer exists

### Requirement: Cancel a booking
Cancelling SHALL mark a booking as cancelled with time and acting user; it SHALL NOT delete it. A cancelled booking SHALL NOT count as a conflict, SHALL get no reminder and SHALL NOT be changed again. A booking SHALL be cancellable only before its end.

#### Scenario: Cancelled booking frees the resource
- **GIVEN** "Laser cutter" with 1 instance is booked by "jdoe" Monday 13:00–14:00
- **WHEN** the booking is cancelled and "anna" books Monday 13:00–14:00
- **THEN** the booking of "anna" is saved and the booking of "jdoe" shows "cancelled"

### Requirement: Who may cancel
The user a booking is for SHALL cancel it until the cancellation deadline of its resources (see resources) before the start; if a resource has no deadline, the user SHALL NOT cancel. Holders of "Book for others" SHALL cancel bookings for other users until their end. Holders of `Administrator` SHALL cancel any booking until its end.

#### Scenario: Within the deadline
- **GIVEN** "Laser cutter" with cancellation deadline 1440 minutes and a booking of "jdoe" for Wednesday 13:00
- **WHEN** "jdoe" cancels it Monday 12:00
- **THEN** the booking is cancelled

#### Scenario: Deadline passed
- **GIVEN** the same booking
- **WHEN** "jdoe" cancels it Tuesday 14:00
- **THEN** the cancellation is rejected with "cancellation was possible until Tuesday 13:00"

#### Scenario: Self-cancellation disabled
- **GIVEN** "Laser cutter" has no cancellation deadline
- **WHEN** "jdoe" cancels a booking of it
- **THEN** the cancellation is rejected with "this booking cannot be cancelled by you"

#### Scenario: Several resources
- **GIVEN** a booking of "Prusa MK4" (deadline 60) and "Laser cutter" (deadline 1440)
- **WHEN** "jdoe" cancels 120 minutes before the start
- **THEN** the cancellation is rejected, because the longest deadline applies

#### Scenario: Staff cancels after the deadline
- **GIVEN** "assistant" holds "Book for others" and "jdoe" has a booking starting in 30 minutes
- **WHEN** "assistant" cancels it
- **THEN** the booking is cancelled

### Requirement: Change a booking
Holders of "Book for others" (`Administrator` included) SHALL change bookings until their end, for other users and for themselves: interval, resources, option values, note, attribute values and "send reminder". Other users SHALL NOT change bookings, also not their own. A change SHALL be checked like a new booking for the booking's user with the changing user as booking user, excluding the booking itself from conflicts; an unchanged start in the past SHALL be allowed. Prices SHALL be recomputed.

#### Scenario: Own booking
- **GIVEN** "jdoe" holds "Book resources" and has a booking
- **WHEN** "jdoe" tries to change it
- **THEN** the change is rejected with "own bookings cannot be changed; cancel and book again"

#### Scenario: Staff changes an own booking
- **GIVEN** "assistant" holds "Book for others" and has "Prusa MK4" Monday 13:00–15:00
- **WHEN** "assistant" changes the end to 16:00 and "Prusa MK4" is free until 16:00
- **THEN** the booking ends at 16:00 and the price is recomputed

#### Scenario: Staff extends a running booking
- **GIVEN** "assistant" holds "Book for others"; "jdoe" has "Prusa MK4" Monday 13:00–15:00 and it is Monday 14:00
- **WHEN** "assistant" changes the end to 16:00 and "Prusa MK4" is free until 16:00
- **THEN** the booking ends at 16:00 and the price is recomputed

#### Scenario: Change into a conflict
- **GIVEN** "Laser cutter" with 1 instance is also booked by "anna" Monday 15:00–16:00
- **WHEN** "assistant" changes the booking of "jdoe" to Monday 14:00–15:30
- **THEN** the change is rejected with "Laser cutter is already booked 15:00–16:00"

### Requirement: Concurrent changes
A change SHALL be saved only if the booking was not changed or cancelled since the changing user opened it. Otherwise it SHALL be rejected and the user SHALL reload the booking.

#### Scenario: Two staff members edit the same booking
- **GIVEN** "assistant" and an administrator open the booking of "jdoe"
- **WHEN** the administrator saves a change and then "assistant" saves a change
- **THEN** the change of "assistant" is rejected with "changed in the meantime" and the administrator's change remains

### Requirement: Change and cancel events
The system SHALL record "booking changed" with the acting user and the changed fields, and "booking cancelled" with the acting user.

#### Scenario: Log cancellation
- **WHEN** "jdoe" cancels a booking of "Laser cutter"
- **THEN** the event log contains "booking cancelled" naming "jdoe" and "Laser cutter"

### Requirement: View bookings permission
The system SHALL define the permission "View bookings". Holders and holders of `Administrator` SHALL list all bookings and open every booking. Other users SHALL open only bookings that are for them; for other bookings, also bookings they made for others, they SHALL get "not found". "Book for others" SHALL NOT grant viewing.

#### Scenario: Staff without view permission
- **GIVEN** "assistant" holds "Book for others" but not "View bookings", and "anna" booked for herself
- **WHEN** "assistant" opens the booking of "anna"
- **THEN** "not found" is shown

#### Scenario: Booking made for another user
- **GIVEN** "assistant" holds "Book for others" and booked for "jdoe"
- **WHEN** "assistant" opens that booking
- **THEN** "not found" is shown

#### Scenario: Viewer
- **GIVEN** "desk" holds "View bookings"
- **WHEN** "desk" opens the booking of "anna"
- **THEN** the details are shown

### Requirement: Booking history
Each booking SHALL keep a history entry when it is created, changed, cancelled or loses a resource because the resource is deleted. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (interval, resources with options, note, attributes, reminder). Entries SHALL NOT be edited; they SHALL be deleted only with the booking or when it is anonymized. A deleted acting user's entries SHALL remain without user.

#### Scenario: Note changed
- **GIVEN** a booking of "jdoe" with note "PLA"
- **WHEN** "assistant" changes the note to "PETG"
- **THEN** the booking has a history entry "changed" by "assistant" with field note, old value "PLA" and new value "PETG"

#### Scenario: Resource deleted
- **GIVEN** a booking of "anna" with "Prusa MK4" and "Laser cutter"
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking has a history entry "changed" with field resources, old value both resources and new value "Prusa MK4"

### Requirement: Bookings of events
A booking of an event SHALL contain one resource, the event period and a link to the event. It SHALL be checked against blocked times and bookings of other events (see events, "Resources must be available") and, for the responsible user, for access, self-booking and opening hours; not for slots, minimum duration or options. Its price SHALL be 0. It SHALL be created, changed and cancelled only through its event, with history entries, and SHALL NOT be recorded as booking events.

#### Scenario: Cancel an event booking directly
- **GIVEN** the event "Laser cutter introduction" uses "Laser cutter" with responsible "assistant"
- **WHEN** "assistant" tries to cancel the booking from the booking pages
- **THEN** the cancellation is rejected with "this booking belongs to an event"

#### Scenario: Event moved
- **GIVEN** the same event Monday 09:45–11:15
- **WHEN** the event is moved to Tuesday 09:45–11:15
- **THEN** its booking has the interval Tuesday 09:45–11:15 and a history entry "changed"

#### Scenario: Responsible user without access
- **GIVEN** "Laser cutter" is restricted to role "Laser" and "assistant" does not hold it
- **WHEN** an event using "Laser cutter" with responsible "assistant" is saved
- **THEN** the save is rejected with "Laser cutter: no permission for this resource"

#### Scenario: Outside the responsible user's opening hours
- **GIVEN** "Laser cutter" is open Monday 12:00–20:00 for "assistant"
- **WHEN** an event using "Laser cutter" Monday 09:45–11:15 with responsible "assistant" is saved
- **THEN** the save is rejected with "Laser cutter: outside opening hours"

#### Scenario: Odd times inside opening hours
- **GIVEN** "Laser cutter" has 30-minute slots and "assistant" holds a role schedule open Monday 07:00–22:00
- **WHEN** an event using "Laser cutter" Monday 09:45–11:15 with responsible "assistant" is saved
- **THEN** the booking for "assistant" Monday 09:45–11:15 is saved

### Requirement: Buffers between bookings
For the instance limit (see "Instances limit concurrent bookings"), a booking SHALL count from its start minus the part of the buffer before that exceeds the buffer after, until its end plus the buffer after. Two consecutive bookings on one instance SHALL so be at least the larger buffer apart. A violation SHALL name the resource and the conflicting booking with its buffer.

#### Scenario: Cooling time after a booking
- **GIVEN** "Laser cutter" with 1 instance, buffer after 30, is booked Monday 13:00–14:00
- **WHEN** "anna" books it Monday 14:00–15:00
- **THEN** the booking is rejected with "Laser cutter is already booked 13:00–14:00 (with buffer until 14:30)"

#### Scenario: Buffers do not add up
- **GIVEN** "Laser cutter" with 1 instance, buffer before 30 and buffer after 30, is booked Monday 13:00–14:00
- **WHEN** "anna" books it Monday 14:30–15:30
- **THEN** the booking is saved

#### Scenario: Buffer of one instance only
- **GIVEN** "Prusa MK4" with 2 instances, buffer after 30, is booked once Monday 13:00–14:00
- **WHEN** "anna" books it Monday 14:00–15:00
- **THEN** the booking is saved

### Requirement: Override booking rules
The permission catalog SHALL contain "Ignore buffer times" and "Ignore minimum duration" in the category "Bookings". When the booking user holds one of them, a violation of the buffers or of the minimum duration SHALL be reported as a warning and SHALL NOT prevent saving. Other rules SHALL still reject the booking.

#### Scenario: Short internal booking
- **GIVEN** "Embroidery machine" with minimum duration 120; "assistant" holds "Book resources" and "Ignore minimum duration"
- **WHEN** "assistant" books it Monday 13:00–14:00
- **THEN** the booking is saved with the warning "shorter than the minimum duration"

#### Scenario: Booking into a buffer
- **GIVEN** "Laser cutter" with 1 instance, buffer after 30, is booked Monday 13:00–14:00; "assistant" holds "Book resources" and "Ignore buffer times"
- **WHEN** "assistant" books it Monday 14:00–15:00
- **THEN** the booking is saved with a warning naming the buffer

#### Scenario: Overlap is still rejected
- **GIVEN** the same booking and "assistant" holds "Ignore buffer times"
- **WHEN** "assistant" books "Laser cutter" Monday 13:30–14:30
- **THEN** the booking is rejected with "Laser cutter is already booked 13:00–14:00"
