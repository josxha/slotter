# bookings Specification

## Purpose

Booking one or more resources for one interval: rules, instance limit, price, cancellation, changes by staff, and what happens when resources, options or accounts are deleted.

## Requirements

### Requirement: Rules checked when booking
Creating a booking SHALL check the booked resource with the resource rule check (access, self-booking, booking for others, slot boundary, minimum duration, opening hours, options) for the booking user and the user the booking is for. If it violates a rule, nothing SHALL be saved and every violation SHALL be reported with the resource name.

#### Scenario: One resource violates a rule
- **GIVEN** "jdoe" has no access to "Laser cutter"
- **WHEN** "jdoe" books "Laser cutter" for Monday 13:00–14:00
- **THEN** no booking is saved and "Laser cutter: no permission for this resource" is reported

### Requirement: Start not in the past
A booking SHALL be rejected if the slot that begins at its start has already ended at the current local time of the installation. The running slot SHALL be bookable.

#### Scenario: Start in an ended slot
- **GIVEN** "Laser cutter" has 30-minute slots and it is Monday 13:40
- **WHEN** "jdoe" books Monday 13:00–14:00
- **THEN** the booking is rejected with "start is in the past"

#### Scenario: Running slot
- **GIVEN** "Laser cutter" has 30-minute slots and it is Monday 13:40
- **WHEN** "jdoe" books Monday 13:30–14:00
- **THEN** the booking is saved

### Requirement: Instances limit concurrent bookings
At every moment of the interval, the number of bookings of a resource that overlap it, including the new one, plus the instances blocked by blocks (see blocks) SHALL NOT exceed the resource's number of instances. Two intervals SHALL overlap if each starts before the other ends; adjacent bookings SHALL NOT overlap. A violation SHALL name the resource and the time range of the conflicting bookings, or the period and reason of the block.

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
For the booked resource the system SHALL store the price per hour and the price per day (resource rules: resource price and selected values) and the name, price and price unit of each selected value at the time of booking. The total SHALL be the price per hour times the duration in hours plus the price per day times the duration in days (1 day = 24 hours), rounded to 2 decimals. Later price changes SHALL NOT change stored bookings.

#### Scenario: Price with material
- **GIVEN** "Prusa MK4" with price 1.00 and "PLA" 0.50 (adds)
- **WHEN** "jdoe" books it with "PLA" for 90 minutes
- **THEN** the booking shows 1.50 per hour and 2.25 in total

#### Scenario: Price changed later
- **GIVEN** the same booking
- **WHEN** an administrator changes the price of "PLA" to 0.80
- **THEN** the booking still shows 2.25

#### Scenario: Price per day
- **GIVEN** "Sewing machine" with price 20.00 per day
- **WHEN** "jdoe" books it for 36 hours
- **THEN** the booking shows 20.00 per day and 30.00 in total

#### Scenario: Prices per hour and per day
- **GIVEN** "Sewing machine" with price 20.00 per day and "Thread" 0.50 per hour (adds)
- **WHEN** "jdoe" books it with "Thread" for 12 hours
- **THEN** the booking shows 0.50 per hour, 20.00 per day and 16.00 in total

#### Scenario: Price unit changed later
- **GIVEN** "jdoe" booked "Sewing machine" with price 20.00 per day for 24 hours
- **WHEN** an administrator changes the price of "Sewing machine" to 2.00 per hour
- **THEN** the booking still shows 20.00

### Requirement: Booking events
The system SHALL record event "booking created" in the event log with the booking user, the user the booking is for, the resource names and the interval.

#### Scenario: Log a booking for oneself
- **WHEN** "jdoe" books "Laser cutter" Monday 13:00–14:00
- **THEN** the event log contains an entry naming "jdoe", "Laser cutter" and the interval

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

### Requirement: Change a booking
Holders of "Book for others" (`Administrator` included) SHALL change bookings until their end, for other users and for themselves: interval, resource, option values, note, attribute values and "send reminder". Other users SHALL NOT change bookings, also not their own. A change SHALL be checked like a new booking for the booking's user with the changing user as booking user, excluding the booking itself from conflicts; an unchanged start in the past SHALL be allowed. Prices SHALL be recomputed.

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
The system SHALL define the permission "View bookings". Holders and holders of `Administrator` SHALL list all bookings and open every booking. Other users SHALL open only bookings that are for them and the bookings of events they are responsible for; for other bookings, also bookings they made for others, they SHALL get "not found". "Book for others" SHALL NOT grant viewing.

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

#### Scenario: Responsible user opens an event booking
- **GIVEN** "assistant" is responsible for the event "Laser cutter introduction" that uses "Laser cutter" and does not hold "View bookings"
- **WHEN** "assistant" opens the event's booking
- **THEN** the details are shown

### Requirement: Booking history
Each booking SHALL keep a history entry when it is created, changed or cancelled. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (interval, resource with options, note, attributes, reminder). Entries SHALL NOT be edited; they SHALL be deleted only with the booking or when it is anonymized. A deleted acting user's entries SHALL remain without user.

#### Scenario: Note changed
- **GIVEN** a booking of "jdoe" with note "PLA"
- **WHEN** "assistant" changes the note to "PETG"
- **THEN** the booking has a history entry "changed" by "assistant" with field note, old value "PLA" and new value "PETG"

#### Scenario: Resource deleted
- **GIVEN** a booking of "anna" with "Laser cutter"
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking and its history no longer exist

### Requirement: Bookings of events
A booking of an event SHALL have one resource, the event period, a link to the event and no user. It SHALL be checked against blocks and bookings of other events (see events, "Resources must be available") and, for the responsible user, for access, self-booking and opening hours, not for slots, minimum duration or options. Its price SHALL be 0 unless its event is on a budget. It SHALL change only through its event, with history entries, and SHALL NOT be recorded as booking events.

#### Scenario: Cancel an event booking directly
- **GIVEN** the event "Laser cutter introduction" uses "Laser cutter" with responsible "assistant"
- **WHEN** "assistant" tries to cancel the booking from the booking pages
- **THEN** the cancellation is rejected with "this booking belongs to an event"

#### Scenario: Event moved
- **GIVEN** the same event Monday 09:45–11:15
- **WHEN** an authorized user tries to move the event to Tuesday 09:45–11:15
- **THEN** its booking keeps the interval Monday 09:45–11:15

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
- **THEN** the event's booking Monday 09:45–11:15 is saved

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

### Requirement: Booking content
A booking SHALL have the user it is for, the booking user, a start and an end (local wall-clock times, start inclusive, end exclusive), an optional note (at most 2000 characters), the values of the booking attributes (see booking-attributes), the time of creation, and exactly one booked resource with the selected option values.

#### Scenario: Two resources at the same time
- **WHEN** "jdoe" books "Prusa MK4" and then "Laser cutter" for Monday 13:00–14:00
- **THEN** two bookings exist for "jdoe", each with one resource

#### Scenario: Note too long
- **WHEN** a booking is saved with a note of 2001 characters
- **THEN** the booking is rejected with a message at the note

### Requirement: Deleted resources and options
Deleting a resource SHALL delete every booking of that resource. For bookings that have not ended and are not cancelled, the user SHALL get the cancellation email and the system SHALL record "booking cancelled". Deleting an option or value SHALL keep bookings with the stored value name and price.

#### Scenario: Booking of another resource stays
- **GIVEN** upcoming bookings of "anna" for "Prusa MK4" and for "Laser cutter" at the same time
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking of "Prusa MK4" still exists and "anna" gets the cancellation email for "Laser cutter"

#### Scenario: Upcoming booking deleted
- **GIVEN** an upcoming booking of "jdoe" with "Laser cutter" only
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking no longer exists and "jdoe" gets the cancellation email

#### Scenario: Value deleted
- **GIVEN** a booking with "Material: PETG"
- **WHEN** the value "PETG" is removed from "Material"
- **THEN** the booking still shows "PETG" with its stored price

### Requirement: Cancellation rights
The user a booking is for SHALL cancel it until the cancellation deadline of its resource (see resources) before the start; if the resource has no deadline, the user SHALL NOT cancel. Holders of "Book for others" SHALL cancel bookings for other users until their end. Holders of `Administrator` SHALL cancel any booking until its end.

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

#### Scenario: Deadline of the booked resource
- **GIVEN** "jdoe" has bookings of "Prusa MK4" (deadline 60) and "Laser cutter" (deadline 1440) at the same time
- **WHEN** "jdoe" cancels both 120 minutes before the start
- **THEN** the booking of "Prusa MK4" is cancelled and the cancellation of "Laser cutter" is rejected

#### Scenario: Staff cancels after the deadline
- **GIVEN** "assistant" holds "Book for others" and "jdoe" has a booking starting in 30 minutes
- **WHEN** "assistant" cancels it
- **THEN** the booking is cancelled

### Requirement: Payment status
A booking with a total above 0 SHALL be "paid" when its payments cover the total, otherwise "not paid" with the open amount. Payments are a budget charge ("paid via <budget>", see budgets), or wallet and manual payments (see wallets, "Manual payment"). Each change SHALL be kept with source, amount, time and acting user in the history and as "booking payment changed" in the event log. The system SHALL NOT collect payments. Bookings with total 0 SHALL have no payment status.

#### Scenario: Paid at the desk
- **GIVEN** "jdoe" has a booking of "Laser cutter" with total 12.00
- **WHEN** "assistant" holds "Book for others" and marks it as paid
- **THEN** the booking shows "paid" with the time and "assistant"

#### Scenario: Without permission
- **GIVEN** "jdoe" holds "Book resources" and has a booking with total 12.00
- **WHEN** "jdoe" tries to mark it as paid
- **THEN** the change is rejected and the booking stays "not paid"

#### Scenario: Free booking
- **GIVEN** a booking with total 0.00
- **WHEN** "assistant" opens its details page
- **THEN** no payment status is shown

#### Scenario: Charged booking
- **GIVEN** "jdoe" has a booking with total 12.00 charged to "Drone prototype"
- **WHEN** "assistant" opens its details page
- **THEN** the details page shows "paid via Drone prototype" and offers no "Mark as not paid"

#### Scenario: Wallet balance below the total
- **GIVEN** the wallet of "jdoe" has balance 8.00
- **WHEN** "jdoe" books with total 12.00 and uses the wallet balance
- **THEN** the booking is "not paid" with 8.00 from the wallet and 4.00 open

### Requirement: Start within the booking horizon
A booking SHALL be rejected if its start lies later than the current local time plus the booking horizon of its resource (see resources); the end SHALL NOT count. The message SHALL name the latest possible start. A change SHALL keep an unchanged start beyond the horizon. Bookings of events and blocks SHALL NOT be limited by the horizon.

#### Scenario: Start beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00
- **WHEN** "jdoe" books "Laser cutter" for Tuesday 13:00–14:00 next week
- **THEN** the booking is rejected with "can be booked at most 7 days ahead, latest start Monday 09:00 next week"

#### Scenario: Start within the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00
- **WHEN** "jdoe" books "Laser cutter" for Friday 13:00–14:00
- **THEN** the booking is saved

#### Scenario: Unchanged start after the horizon was shortened
- **GIVEN** "jdoe" has "Laser cutter" Tuesday 13:00–14:00 next week and "Laser cutter" now has booking horizon 1440 minutes
- **WHEN** "assistant" changes the end to 15:00
- **THEN** the booking ends at 15:00

#### Scenario: Event beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 1440 minutes and it is Monday 09:00
- **WHEN** an event using "Laser cutter" Tuesday 13:00–14:00 next week is saved
- **THEN** the event's booking is saved

### Requirement: Ignore the booking horizon
The permission catalog SHALL contain "Ignore booking horizon" in the category "Bookings". When the booking user holds it (`Administrator` holds it implicitly), a start beyond the booking horizon SHALL be reported as a warning and SHALL NOT prevent saving. "Book for others" alone SHALL NOT lift the horizon, also not when booking for another user.

#### Scenario: Staff books beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00; "assistant" holds "Book resources" and "Ignore booking horizon"
- **WHEN** "assistant" books "Laser cutter" for Tuesday 13:00–14:00 next week
- **THEN** the booking is saved with the warning "can be booked at most 7 days ahead"

#### Scenario: Book for others is limited
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00; "assistant" holds "Book for others" but not "Ignore booking horizon"
- **WHEN** "assistant" books "Laser cutter" for "jdoe" for Tuesday 13:00–14:00 next week
- **THEN** the booking is rejected with "can be booked at most 7 days ahead, latest start Monday 09:00 next week"

### Requirement: Manual payment
A manual payment is paid outside Slotter, e.g. at the desk. Holders of "Book for others" SHALL mark the open amount of a booking not charged to a budget as paid manually, with optional payment details (at most 200 characters, e.g. a transaction ID), and mark it as not paid again, which removes the manual payments. Payment details SHALL be shown to holders of "Book for others" and in the history.

#### Scenario: Payment details
- **GIVEN** "jdoe" has a booking with total 12.00 and "assistant" holds "Book for others"
- **WHEN** "assistant" marks it as paid with payment details "Receipt 1042"
- **THEN** the booking shows "paid" and the payment details "Receipt 1042"

#### Scenario: Rest after the wallet
- **GIVEN** "jdoe" has a booking with total 12.00 with 8.00 from the wallet
- **WHEN** "assistant" marks it as paid
- **THEN** the booking is "paid" with 8.00 from the wallet and 4.00 manual
