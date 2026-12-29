# Spec Delta

## Purpose

Pages for lending: lending settings in resource and group forms, loan actions on the booking details page, loan states in lists and the loans page for staff.

## ADDED Requirements

### Requirement: Lending settings in forms
The resource and group forms SHALL offer "Lendable" and, when lendable, the late fee (none, amount with unit hour, day or week, or factor of the loan price). The resource form SHALL show them as one override of the group's lending settings. Members SHALL NOT show them.

#### Scenario: Make a resource lendable
- **GIVEN** an authorized user opens `/resources/new`
- **WHEN** the user saves "Camera" as lendable with the late fee 5.00 per day
- **THEN** `/resources` lists "Camera" and its form shows "Lendable" with the late fee 5.00 per day

### Requirement: Devices on the booking page
For a lendable resource, the booking page SHALL offer "Further devices" with one line per device.

#### Scenario: Devices entered
- **GIVEN** "Camera" is lendable and "jdoe" holds "Book resources"
- **WHEN** "jdoe" opens `/book`
- **AND** "jdoe" selects "Camera", enters the devices "Tripod" and books
- **THEN** the details page shows "Further devices: Tripod"

### Requirement: Loan on the details page
The details page of a loan SHALL show its state, the devices, the hand-over with time, user and answers, and the late fee. It SHALL offer "Hand over", "Extend" and "Complete" ("Return" for loans) to those allowed to do so in the loan's state (see lending).

#### Scenario: Hand over from the details page
- **GIVEN** "Camera" has the hand-over field "Device complete and working" (checkbox) and "jdoe" has a reserved loan starting today
- **AND** "desk" holds "Complete bookings"
- **WHEN** "desk" opens the details page of the loan
- **AND** "desk" clicks "Hand over", checks "Device complete and working" and confirms
- **THEN** the details page shows "lent" and "Device complete and working: yes"

#### Scenario: Extend from the details page
- **GIVEN** "jdoe" has a lent loan of "Camera" until Wednesday 10:00 and it is Tuesday 12:00
- **AND** the wallet of "jdoe" has balance 50.00
- **WHEN** "jdoe" opens the details page of the loan
- **AND** "jdoe" clicks "Extend", chooses Thursday 10:00, pays from the wallet and confirms
- **THEN** the details page shows the end Thursday 10:00 and the new total

#### Scenario: Extension needs payment
- **GIVEN** "Camera" with price 10.00 per day is lent to "jdoe" until Wednesday 10:00 and it is Tuesday 12:00
- **WHEN** "jdoe" opens the details page of the loan and clicks "Extend"
- **AND** "jdoe" chooses Thursday 10:00
- **THEN** the dialog shows the added amount 10.00 and the payment choice

#### Scenario: Return with late fee
- **GIVEN** "Camera" with the late fee 5.00 per day is lent to "jdoe" until Monday 10:00 and it is Tuesday 12:00
- **WHEN** "desk" opens the details page of the loan and clicks "Return"
- **THEN** the dialog shows the late fee 10.00 with the choice to waive it

### Requirement: Loan states in lists
The bookings page and all bookings SHALL show the state of each loan ("reserved", "lent", "overdue", "returned", "not picked up").

#### Scenario: Overdue in the list
- **GIVEN** "jdoe" has a lent loan of "Camera" that ended an hour ago
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the loan of "Camera" shows "overdue"

### Requirement: Loans page
The page `/loans` SHALL require "Complete bookings" and SHALL list loans to hand over today, lent loans and overdue loans, each with user, resource, devices, end and state, overdue first, linking to the details page. The navigation SHALL have the entry "Loans" among the daily entries for holders of "Complete bookings".

#### Scenario: Loans of the day
- **GIVEN** "jdoe" has a reserved loan of "Camera" starting today and "anna" a lent loan of "Drill" that ended yesterday
- **WHEN** a user who holds "Complete bookings" opens `/loans`
- **THEN** the page lists "Drill" of "anna" as "overdue" before "Camera" of "jdoe" as "reserved"

#### Scenario: Without permission
- **WHEN** a user who holds every permission but not "Complete bookings" opens `/loans`
- **THEN** the access denied page is shown

### Requirement: New loan without a resource
The loans page SHALL offer "New loan without resource" to holders of "Book for others", leading to `/loans/new` with user, start, end, devices and optional price.

#### Scenario: Create from the loans page
- **GIVEN** "desk" holds "Complete bookings" and "Book for others"
- **WHEN** "desk" opens `/loans/new`
- **AND** "desk" chooses "jdoe", enters the device "Soldering iron" and saves
- **THEN** the details page of the new loan shows "Soldering iron" and "reserved"

#### Scenario: New loan without permission
- **WHEN** a user who holds every permission but not "Book for others" opens `/loans/new`
- **THEN** the access denied page is shown

### Requirement: Localized lending pages
Lending settings, loan actions, loan states and the loans page SHALL be shown in the UI language.

#### Scenario: German loans page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/loans`
- **THEN** all labels are German
