# event-registration-ui Specification

## Purpose

Pages for event registration: events overview, event page, participant list, registration settings in the event form and registrations on the bookings page.

## Requirements

### Requirement: Events overview for participants
`/events` SHALL list for every signed-in user the scheduled events that have not ended and that the user may view (see event-registration, "Viewing an event") apart from those only visible through "Manage events", sorted by start, with name, period, fee, free places, "registered" for own registrations and "waiting list" for own waiting-list entries. Filter: a search text on name and description.

#### Scenario: Search an introduction
- **GIVEN** "Laser cutter introduction" and "3D printing workshop" are open for all signed-in users
- **WHEN** "jdoe" searches "laser"
- **THEN** only "Laser cutter introduction" is listed

#### Scenario: Restricted event hidden
- **GIVEN** "Advanced 3D printing" is restricted to "3D printing basics" and "jdoe" does not hold it
- **WHEN** "jdoe" opens `/events`
- **THEN** "Advanced 3D printing" is not listed

#### Scenario: Own waiting-list entry
- **GIVEN** "jdoe" is on the waiting list of "Laser cutter introduction"
- **WHEN** "jdoe" opens `/events`
- **THEN** "Laser cutter introduction" shows "waiting list"

### Requirement: Event page
`/events/{id}` SHALL show name, description, period, fee, free places and the registration state of the current user. If the user may register, it SHALL show the questions, the option "send reminder" and the button "Register"; if registered and not started, "Cancel registration" with confirmation. Holders of "Manage events" SHALL also get "Edit", "Copy", "Cancel event", the participant list, the waiting list and the history.

#### Scenario: Register from the event page
- **GIVEN** "Laser cutter introduction" has 2 free places
- **WHEN** "jdoe" opens it, checks the required question and selects "Register"
- **THEN** "jdoe" is shown as registered and the page shows 1 free place

#### Scenario: Full event
- **GIVEN** the event has no free place
- **WHEN** "anna" opens it
- **THEN** "Notify me when a place becomes free" is shown instead of "Register" and "no places left" is shown

### Requirement: Participant list
The participant list SHALL show per registration the participant's name and email, registration time, answers, fee with paid mark or "paid via <budget>" and purpose, completion mark; cancelled ones only with "show cancelled", with reason. It SHALL offer "remove" with an optional reason, "paid" for uncharged fees above 0 and, after the start, "completed". The waiting list SHALL show per entry the name, email and time of joining, and offer "remove" with an optional reason.

#### Scenario: Mark completed
- **GIVEN** the event started and "jdoe" is registered
- **WHEN** "assistant" selects "completed" for "jdoe"
- **THEN** the list shows "jdoe" as completed

#### Scenario: Remove from the waiting list
- **GIVEN** "jdoe" is on the waiting list of an event tomorrow
- **WHEN** "assistant" selects "remove" for "jdoe" in the waiting list and confirms
- **THEN** the waiting list does not show "jdoe"

### Requirement: Registration settings in the event form
The event form SHALL offer one choice "Registration": "No registration required", "All signed-in users can register" or "Only holders of selected roles can register". The role selection SHALL be shown only for the third option. For the second and third option the form SHALL offer the completion roles (several can be selected; only roles the user holds) and questions that can be added, removed and reordered; for the first option these SHALL be hidden.

#### Scenario: Add a quiz question
- **WHEN** the user selects "All signed-in users can register"
- **AND** the user adds a required checkbox "I passed the online quiz" with link `https://example.org/quiz` and saves
- **THEN** the event page shows the question with the label as link

#### Scenario: No registration hides the settings
- **WHEN** the user selects "No registration required"
- **THEN** the completion roles and the questions are not shown

#### Scenario: Restricted registration
- **WHEN** the user selects "Only holders of selected roles can register"
- **THEN** the role selection is shown

### Requirement: Registrations in my bookings
`/bookings` SHALL list the current user's registrations and waiting-list entries of events that have not ended in a section "Events", sorted by start, each linking to the event page; waiting-list entries with "waiting list". Cancelled registrations and ended entries SHALL be shown only with "show cancelled", with reason.

#### Scenario: Upcoming registration
- **GIVEN** "jdoe" is registered for "Laser cutter introduction" on Monday
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the section "Events" lists "Laser cutter introduction" with a link to its page

#### Scenario: Waiting-list entry in my bookings
- **GIVEN** "jdoe" is on the waiting list of "Laser cutter introduction"
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the section "Events" lists "Laser cutter introduction" with "waiting list"

### Requirement: Localized registration pages
All texts of the registration pages and emails SHALL be available in English and German. Question labels and choices SHALL be shown as entered.

#### Scenario: German event page
- **GIVEN** the UI language is German
- **WHEN** "jdoe" opens an event page
- **THEN** all labels are German

### Requirement: Sort and search participants
The participant list SHALL be sorted by registration time and sortable by name, registration time, paid or completed. A search field SHALL filter it by name and email, case-insensitive.

#### Scenario: Search a participant
- **GIVEN** "jdoe" and "anna" are registered
- **WHEN** the manager searches "anna"
- **THEN** only "anna" is listed

### Requirement: Event bookings on the event page
The event page SHALL list the event's bookings by resource, each linking to its details page, for users who may open them (see bookings, "View bookings permission"). Others SHALL NOT see the list.

#### Scenario: Responsible user opens the booking
- **GIVEN** "assistant" is responsible for the event "Laser cutter introduction" that uses "Laser cutter" and does not hold "View bookings"
- **WHEN** "assistant" selects "Laser cutter" under "Bookings" on the event page
- **THEN** the details page of the event's booking is shown

#### Scenario: Participant sees no bookings
- **GIVEN** "jdoe" is registered for the event "Laser cutter introduction" that uses "Laser cutter"
- **WHEN** "jdoe" opens the event page
- **THEN** no list "Bookings" is shown

### Requirement: Waiting list on the event page
If the user may join the waiting list, the event page SHALL show "Notify me when a place becomes free" instead of the questions and "Register". If the user is on the waiting list, it SHALL state that they will be notified and offer "Stop notifications". If a place is free, users on the waiting list SHALL see the registration form as usual. For a full event it SHALL show the number of users on the waiting list.

#### Scenario: Join the waiting list from the event page
- **GIVEN** the event has no free place and 1 user on the waiting list
- **WHEN** "anna" opens it and selects "Notify me when a place becomes free"
- **THEN** the page states that "anna" will be notified and shows "2 on the waiting list"

#### Scenario: Stop notifications
- **GIVEN** "anna" is on the waiting list of a full event
- **WHEN** "anna" opens it and selects "Stop notifications"
- **THEN** "anna" is not on the waiting list

### Requirement: Payment choice when registering
If the event's fee is above 0, the event page SHALL ask for "Payment" (and "Purpose" for a budget) and offer "Use wallet balance" when registering, like the booking page (see booking-ui, "Payment choice on the booking page", "Use wallet balance"). It SHALL show the payment status of the user's own registration. Joining the waiting list SHALL NOT ask for a payment.

#### Scenario: Register on a budget
- **GIVEN** "jdoe" is a member of "Drone prototype" and "Laser cutter introduction" has fee 20.00 and free places
- **WHEN** "jdoe" chooses "Drone prototype" in "Payment", enters the purpose "Training for the prototype" and selects "Register"
- **THEN** "jdoe" is shown as registered with "paid via Drone prototype"

#### Scenario: Register with too little wallet balance
- **GIVEN** the wallet of "jdoe" has balance 15.00 and "Laser cutter introduction" has fee 20.00 and free places
- **WHEN** "jdoe" turns on "Use wallet balance" and selects "Register"
- **THEN** "jdoe" is shown as registered with "not paid" and 5.00 open

### Requirement: Minimum participants in the event form
For the options "All signed-in users can register" and "Only holders of selected roles can register" the event form and the template form SHALL offer the minimum number of participants and its deadline as amount and unit ("minutes", "hours", "days"). For "No registration required" these fields SHALL be hidden and the minimum SHALL be removed.

#### Scenario: Set a minimum
- **WHEN** the user selects "All signed-in users can register"
- **AND** the user enters minimum 4 and deadline 2 "days" and saves
- **THEN** the event page shows the minimum of 4 participants

#### Scenario: No registration hides the minimum
- **WHEN** the user selects "No registration required"
- **THEN** the minimum and the deadline are not shown

### Requirement: Minimum participants on the event page
Until its deadline, the page of a scheduled event with a minimum SHALL show to everyone who may view it the minimum and the date and time of the deadline, and that the event is cancelled if fewer participants are registered then. After the deadline the note SHALL NOT be shown.

#### Scenario: Note before the deadline
- **GIVEN** "3D printing workshop" on Friday 14:00 has minimum 4 and deadline 2 days
- **WHEN** "jdoe" opens the event on Monday
- **THEN** the page shows minimum 4 participants and deadline Wednesday 14:00

#### Scenario: No note after the deadline
- **GIVEN** the deadline of "3D printing workshop" passed with 4 registered participants
- **WHEN** "jdoe" opens the event
- **THEN** no minimum is shown

### Requirement: Pay a registration later from the wallet
The event page SHALL offer "Pay from wallet" to a registered participant whose fee is "not paid" and not charged to a budget, if the wallet balance is above 0. The participant list SHALL show payments with source and amount, offer "Mark as paid" with "Payment details", and offer "Refund to wallet" to holders of "Manage wallets" for cancelled registrations with manual payments, with confirmation.

#### Scenario: Pay the fee from the event page
- **GIVEN** "jdoe" is registered for a workshop with fee 20.00 that is "not paid" and the wallet has balance 25.00
- **WHEN** "jdoe" opens the event and selects "Pay from wallet"
- **THEN** "jdoe" is shown as registered with "paid"
