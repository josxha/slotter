# budgets Specification

## Purpose

Budgets that bookings, event registrations and events can be charged to: who creates and manages them, who may use them, their limit and the record of changes.

## Requirements

### Requirement: Budget permissions
The permission catalog SHALL contain "Create budgets", "Manage budgets" and "Allow budget overdrafts" in the category "Budgets".

#### Scenario: Permissions offered
- **WHEN** an authorized user opens the permission selection of a role
- **THEN** the category "Budgets" offers "Create budgets", "Manage budgets" and "Allow budget overdrafts"

### Requirement: Budget data
A budget SHALL have a name (1–200 characters), an optional description (at most 2000 characters), an owner (one active user), zero or more members (active users), an amount (at least 0, 2 decimals, in the configured currency), a period with a first and a last day (last day not before the first), the flag "may be overdrawn" (default off), the purpose setting "required", "optional" or "none" (default "required"), the creating user and the creation time.

#### Scenario: Period ends before it starts
- **WHEN** a budget is saved with first day 2027-03-01 and last day 2027-02-28
- **THEN** the save is rejected with a message at the period

#### Scenario: Negative amount
- **WHEN** a budget is saved with amount -1.00
- **THEN** the save is rejected with a message at the amount

### Requirement: Create a budget
Holders of "Create budgets" or "Manage budgets" SHALL create budgets. Only holders of "Allow budget overdrafts" SHALL save a budget with "may be overdrawn" on; for others the save SHALL be rejected.

#### Scenario: Create a budget
- **GIVEN** "assistant" holds "Create budgets"
- **WHEN** "assistant" creates "Drone prototype" with owner "prof", member "jdoe", amount 500.00 and period 2027-01-01 to 2027-06-30
- **THEN** the budget "Drone prototype" exists with these values and "assistant" as creator

#### Scenario: Overdraft without permission
- **GIVEN** "assistant" holds "Create budgets" but not "Allow budget overdrafts"
- **WHEN** "assistant" creates a budget with "may be overdrawn" on
- **THEN** the save is rejected

### Requirement: Change and delete budgets
Only holders of "Manage budgets" SHALL change or delete budgets, every field included. The creator SHALL NOT change or delete a budget without that permission. Changing "may be overdrawn" SHALL also need "Allow budget overdrafts". A budget SHALL be deleted only if nothing is charged to it, cancelled charges included.

#### Scenario: Creator cannot change
- **GIVEN** "assistant" holds only "Create budgets" and created "Drone prototype"
- **WHEN** "assistant" tries to change its amount
- **THEN** the change is rejected

#### Scenario: Manager raises the amount
- **GIVEN** "office" holds "Manage budgets"
- **WHEN** "office" changes the amount of "Drone prototype" from 500.00 to 800.00
- **THEN** "Drone prototype" has the amount 800.00

#### Scenario: Delete a budget with charges
- **GIVEN** a booking is charged to "Drone prototype"
- **WHEN** "office" tries to delete "Drone prototype"
- **THEN** the deletion is rejected with "the budget has charges"

### Requirement: Budget history and events
Each budget SHALL keep a history entry when it is created or changed, with time, acting user and, for changes, the old and new value of each changed field. The system SHALL record "budget created", "budget changed" and "budget deleted" in the event log with the acting user and the budget name. History entries SHALL NOT be edited.

#### Scenario: Amount changed
- **GIVEN** "office" holds "Manage budgets"
- **WHEN** "office" changes the amount of "Drone prototype" from 500.00 to 800.00
- **THEN** the budget has a history entry "changed" by "office" with field amount, old value 500.00 and new value 800.00
- **AND** the event log contains "budget changed" naming "office" and "Drone prototype"

### Requirement: Who may charge a budget
A booking or registration SHALL be charged to a budget only if the user it is for is the budget's owner or a member, the budget's period has not ended and the booking or event lies within it: it starts on or after the first day and ends at the latest when the last day ends. Otherwise the save SHALL be rejected with "<budget>: not available".

#### Scenario: Member books within the period
- **GIVEN** "jdoe" is a member of "Drone prototype" with period 2027-01-01 to 2027-06-30
- **WHEN** "jdoe" books "Laser cutter" on 2027-03-01 with total 12.00 and charges it to "Drone prototype"
- **THEN** the booking is saved and charged to "Drone prototype"

#### Scenario: Outside the period
- **GIVEN** the same budget
- **WHEN** "jdoe" books "Laser cutter" on 2027-07-01 and charges it to "Drone prototype"
- **THEN** the booking is rejected with "Drone prototype: not available"

#### Scenario: Booking runs past the last day
- **GIVEN** the same budget
- **WHEN** "jdoe" books "Laser cutter" from 2027-06-30 20:00 to 2027-07-01 08:00 and charges it to "Drone prototype"
- **THEN** the booking is rejected with "Drone prototype: not available"

#### Scenario: Not a member
- **GIVEN** "anna" is neither owner nor member of "Drone prototype"
- **WHEN** "anna" books "Laser cutter" on 2027-03-01 and charges it to "Drone prototype"
- **THEN** the booking is rejected with "Drone prototype: not available"

### Requirement: Charge content
A charge SHALL store the budget, a purpose (see "Purpose of a charge") and its amount: the booking's total or the registration's fee. Only bookings with a total above 0 and registrations with a fee above 0 SHALL be charged. A charge SHALL be a payment: the booking or registration SHALL be "paid via <budget>" from the time of the charge, with the charging user.

#### Scenario: Charged booking is paid
- **GIVEN** "jdoe" is a member of "Drone prototype"
- **WHEN** "jdoe" books "Laser cutter" with total 12.00 and charges it to "Drone prototype" with purpose "Print prototype"
- **THEN** the booking is "paid via Drone prototype"

### Requirement: Purpose of a charge
A charge SHALL ask for a purpose (at most 200 characters) as the budget's purpose setting says: required with "required", may stay empty with "optional", not asked and not stored with "none". Bookings of an event SHALL have no purpose (see "Events on a budget").

#### Scenario: Purpose missing
- **GIVEN** "jdoe" is a member of "Drone prototype"
- **WHEN** "jdoe" books "Laser cutter" with total 12.00, charges it to "Drone prototype" and leaves the purpose empty
- **THEN** the booking is rejected with a message at the purpose

#### Scenario: Optional purpose left empty
- **GIVEN** "jdoe" is a member of "Drone prototype" with purpose setting "optional"
- **WHEN** "jdoe" books "Laser cutter" with total 12.00, charges it to "Drone prototype" and leaves the purpose empty
- **THEN** the booking is saved and charged to "Drone prototype"

#### Scenario: Budget without purpose
- **GIVEN** "jdoe" is a member of "Drone prototype" with purpose setting "none"
- **WHEN** "jdoe" books "Laser cutter" with total 12.00 and charges it to "Drone prototype" with purpose "Print prototype"
- **THEN** the booking is charged to "Drone prototype" without purpose

### Requirement: Remaining amount
The used amount of a budget SHALL be the sum of the charges of bookings that are not cancelled and of registrations that are registered. The reserved amount SHALL be the sum of the fees of waiting-list entries reserved on the budget (see "Waiting-list reservations"). The income SHALL be the sum of the paid fees of registered participants of events on the budget (see "Events on a budget"). The remaining amount SHALL be the amount plus the income minus the used and the reserved amount.

#### Scenario: Cancelled booking releases its charge
- **GIVEN** "Drone prototype" with amount 500.00 has charges of 100.00 and 50.00
- **WHEN** the booking with 50.00 is cancelled
- **THEN** "Drone prototype" shows used 100.00 and remaining 400.00

#### Scenario: Reserved by a waiting-list entry
- **GIVEN** "Drone prototype" with amount 500.00 has charges of 100.00
- **WHEN** "jdoe" joins the waiting list of a workshop with fee 20.00 on "Drone prototype"
- **THEN** "Drone prototype" shows used 100.00, reserved 20.00 and remaining 380.00

#### Scenario: Income of an event
- **GIVEN** "Drone prototype" with amount 500.00 has charges of 100.00 and the event "Drone workshop" on it
- **WHEN** a participant's fee of 30.00 for "Drone workshop" is marked paid
- **THEN** "Drone prototype" shows income 30.00 and remaining 430.00

### Requirement: Budget limit
A charge or reservation SHALL be rejected with "<budget>: budget exceeded (remaining <amount>)" if the remaining amount after it would be below 0, unless the budget may be overdrawn; then there SHALL be no lower limit. The check SHALL also hold for concurrent charges.

#### Scenario: Budget exceeded
- **GIVEN** "Drone prototype" has 10.00 remaining and may not be overdrawn
- **WHEN** "jdoe" books with total 12.00 and charges it to "Drone prototype"
- **THEN** the booking is rejected with "Drone prototype: budget exceeded (remaining 10.00)"

#### Scenario: Overdrawn budget
- **GIVEN** "Drone prototype" has 10.00 remaining and may be overdrawn
- **WHEN** "jdoe" books with total 12.00 and charges it to "Drone prototype"
- **THEN** the booking is saved and "Drone prototype" shows remaining -2.00

### Requirement: Waiting-list reservations
Joining a waiting list on a budget SHALL reserve the fee, checked like a charge. When the entry gets a place, the reservation SHALL become a charge without a new budget check. When the entry ends without a place, is removed or cancelled, the reservation SHALL be released.

#### Scenario: Promoted from the waiting list
- **GIVEN** "jdoe" waits for a workshop with fee 20.00 reserved on "Drone prototype"
- **WHEN** a place becomes free and "jdoe" gets it
- **THEN** the registration of "jdoe" is "paid via Drone prototype" and "Drone prototype" shows 20.00 more used and 20.00 less reserved

#### Scenario: Waiting in vain
- **GIVEN** "jdoe" waits for a workshop with fee 20.00 reserved on "Drone prototype"
- **WHEN** the workshop starts and "jdoe" got no place
- **THEN** "Drone prototype" no longer reserves the 20.00

### Requirement: Changing a charged booking
When a charged booking is changed, its amount SHALL follow the recomputed total and the change SHALL be checked against the budget without the booking's previous amount. Holders of "Book for others" SHALL also change the budget and the purpose or remove the charge, which makes the booking "not paid"; such changes SHALL be kept in the booking history.

#### Scenario: Longer booking within the budget
- **GIVEN** "Drone prototype" has 10.00 remaining and a charged booking of 12.00
- **WHEN** "assistant" extends the booking so that its total is 20.00
- **THEN** the booking is saved and "Drone prototype" shows remaining 2.00

### Requirement: Later budget changes keep charges
Changing a budget's period, amount, owner or members SHALL NOT change or remove existing charges. A changed booking, or an event with the same responsible user, that keeps its budget SHALL only need to lie within the budget's period and, if its amount grew, enough remaining amount; otherwise the change SHALL be rejected with "<budget>: not available".

#### Scenario: Member removed
- **GIVEN** "jdoe" has a booking charged to "Drone prototype"
- **WHEN** "office" removes "jdoe" from the members
- **THEN** the booking is still charged to "Drone prototype"

#### Scenario: Charged booking moved after the period
- **GIVEN** "jdoe" has a booking on 2027-03-01 charged to "Drone prototype" with period 2027-01-01 to 2027-06-30
- **WHEN** "assistant" moves the booking to 2027-07-01
- **THEN** the booking is rejected with "Drone prototype: not available"

### Requirement: Events on a budget
An event MAY be assigned to a budget that its responsible user may charge for the event's period (see "Who may charge a budget"); otherwise the save SHALL be rejected with "<budget>: not available". The paid fees of its registered participants SHALL count as income of the budget, also when a fee was charged to another budget.

#### Scenario: Responsible user without access to the budget
- **GIVEN** "anna" is neither owner nor member of "Drone prototype"
- **WHEN** an event with responsible "anna" is saved on "Drone prototype"
- **THEN** the save is rejected with "Drone prototype: not available"

### Requirement: Charged bookings of events
The bookings of an event on a budget SHALL cost the regular price of their resource for the event period (without options) and SHALL be charged to the budget without purpose. The budget limit SHALL apply when the event is saved. Removing the budget, cancelling the event or removing a resource SHALL release the charges.

#### Scenario: Event bookings charged
- **GIVEN** "assistant" is a member of "Drone prototype" and "Laser cutter" costs 10.00 per hour
- **WHEN** "assistant" saves the event "Drone workshop" Monday 09:00–11:00 using "Laser cutter" on "Drone prototype"
- **THEN** the event's booking has total 20.00 and is "paid via Drone prototype"

#### Scenario: Event without budget
- **GIVEN** "Laser cutter" costs 10.00 per hour
- **WHEN** an event Monday 09:00–11:00 using "Laser cutter" is saved without budget
- **THEN** the event's booking has total 0.00

### Requirement: Viewing a budget
Holders of "Manage budgets", the owner and the creator SHALL view a budget with all its charges and its history. Members SHALL view the budget's data, amount and only their own charges. Only holders of "Manage budgets" SHALL change anything on the budget page. Others SHALL get "not found".

#### Scenario: Member sees own charges only
- **GIVEN** "jdoe" and "anna" are members of "Drone prototype" and each has a charged booking
- **WHEN** "jdoe" opens the budget
- **THEN** the booking of "jdoe" is listed and the booking of "anna" is not

#### Scenario: Stranger
- **GIVEN** "ben" is neither owner, member nor creator of "Drone prototype" and holds no permission
- **WHEN** "ben" opens the budget
- **THEN** "not found" is shown

### Requirement: Budgets of deleted accounts
When an account is deleted, it SHALL be removed from the members of all budgets. Budgets it owns or created SHALL remain and show "deleted user". Charges SHALL remain as long as their booking or registration remains.

#### Scenario: Owner deleted
- **GIVEN** "prof" owns "Drone prototype"
- **WHEN** an administrator deletes "prof"
- **THEN** "Drone prototype" still exists and shows the owner "deleted user"
