# Spec Delta

## Purpose

Projects with a budget that bookings and event registrations can be charged to: who creates and manages them, who may use the budget, the budget limit and the record of changes.

## ADDED Requirements

### Requirement: Project permissions
The permission catalog SHALL contain "Create projects", "Manage projects" and "Allow project overdrafts" in the category "Projects".

#### Scenario: Permissions offered
- **WHEN** an authorized user opens the permission selection of a role
- **THEN** the category "Projects" offers "Create projects", "Manage projects" and "Allow project overdrafts"

### Requirement: Project data
A project SHALL have a name (1–200 characters), an optional description (at most 2000 characters), an owner (one active user), zero or more members (active users), a budget (at least 0, 2 decimals, in the configured currency), a period with a first and a last day (last day not before the first), the flag "may be overdrawn" (default off), the creating user and the creation time.

#### Scenario: Period ends before it starts
- **WHEN** a project is saved with first day 2027-03-01 and last day 2027-02-28
- **THEN** the save is rejected with a message at the period

#### Scenario: Negative budget
- **WHEN** a project is saved with budget -1.00
- **THEN** the save is rejected with a message at the budget

### Requirement: Create a project
Holders of "Create projects" or "Manage projects" SHALL create projects. Only holders of "Allow project overdrafts" SHALL save a project with "may be overdrawn" on; for others the save SHALL be rejected.

#### Scenario: Create a project
- **GIVEN** "assistant" holds "Create projects"
- **WHEN** "assistant" creates "Drone prototype" with owner "prof", member "jdoe", budget 500.00 and period 2027-01-01 to 2027-06-30
- **THEN** the project "Drone prototype" exists with these values and "assistant" as creator

#### Scenario: Overdraft without permission
- **GIVEN** "assistant" holds "Create projects" but not "Allow project overdrafts"
- **WHEN** "assistant" creates a project with "may be overdrawn" on
- **THEN** the save is rejected

### Requirement: Change and delete projects
Only holders of "Manage projects" SHALL change or delete projects, every field included. The creator SHALL NOT change or delete a project without that permission. Changing "may be overdrawn" SHALL also need "Allow project overdrafts". A project SHALL be deleted only if nothing is charged to it, cancelled charges included.

#### Scenario: Creator cannot change
- **GIVEN** "assistant" holds only "Create projects" and created "Drone prototype"
- **WHEN** "assistant" tries to change its budget
- **THEN** the change is rejected

#### Scenario: Manager raises the budget
- **GIVEN** "office" holds "Manage projects"
- **WHEN** "office" changes the budget of "Drone prototype" from 500.00 to 800.00
- **THEN** "Drone prototype" has the budget 800.00

#### Scenario: Delete a project with charges
- **GIVEN** a booking is charged to "Drone prototype"
- **WHEN** "office" tries to delete "Drone prototype"
- **THEN** the deletion is rejected with "the project has charges"

### Requirement: Project history and events
Each project SHALL keep a history entry when it is created or changed, with time, acting user and, for changes, the old and new value of each changed field. The system SHALL record "project created", "project changed" and "project deleted" in the event log with the acting user and the project name. History entries SHALL NOT be edited.

#### Scenario: Budget changed
- **GIVEN** "office" holds "Manage projects"
- **WHEN** "office" changes the budget of "Drone prototype" from 500.00 to 800.00
- **THEN** the project has a history entry "changed" by "office" with field budget, old value 500.00 and new value 800.00
- **AND** the event log contains "project changed" naming "office" and "Drone prototype"

### Requirement: Who may charge a project
A booking or registration SHALL be charged to a project only if the user it is for is the project's owner or a member, and the booking or event starts on a day within the project's period. Otherwise the save SHALL be rejected with "<project>: not available".

#### Scenario: Member books within the period
- **GIVEN** "jdoe" is a member of "Drone prototype" with period 2027-01-01 to 2027-06-30
- **WHEN** "jdoe" books "Laser cutter" on 2027-03-01 with total 12.00 and charges it to "Drone prototype"
- **THEN** the booking is saved and charged to "Drone prototype"

#### Scenario: Outside the period
- **GIVEN** the same project
- **WHEN** "jdoe" books "Laser cutter" on 2027-07-01 and charges it to "Drone prototype"
- **THEN** the booking is rejected with "Drone prototype: not available"

#### Scenario: Not a member
- **GIVEN** "anna" is neither owner nor member of "Drone prototype"
- **WHEN** "anna" books "Laser cutter" on 2027-03-01 and charges it to "Drone prototype"
- **THEN** the booking is rejected with "Drone prototype: not available"

### Requirement: Charge content
A charge SHALL store the project, a purpose (1–200 characters, required) and its amount: the booking's total or the registration's fee. Only bookings with a total above 0 and registrations with a fee above 0 SHALL be charged.

#### Scenario: Purpose missing
- **GIVEN** "jdoe" is a member of "Drone prototype"
- **WHEN** "jdoe" books "Laser cutter" with total 12.00, charges it to "Drone prototype" and leaves the purpose empty
- **THEN** the booking is rejected with a message at the purpose

### Requirement: Remaining budget
The used budget of a project SHALL be the sum of the amounts of all charges whose booking is not cancelled or whose registration is registered or on the waiting list. The remaining budget SHALL be the budget minus the used budget.

#### Scenario: Cancelled booking releases its charge
- **GIVEN** "Drone prototype" with budget 500.00 has charges of 100.00 and 50.00
- **WHEN** the booking with 50.00 is cancelled
- **THEN** "Drone prototype" shows used 100.00 and remaining 400.00

### Requirement: Budget limit
A charge SHALL be rejected with "<project>: budget exceeded (remaining <amount>)" if the remaining budget after it would be below 0, unless the project may be overdrawn; then there SHALL be no lower limit. The check SHALL also hold for concurrent charges.

#### Scenario: Budget exceeded
- **GIVEN** "Drone prototype" has 10.00 remaining and may not be overdrawn
- **WHEN** "jdoe" books with total 12.00 and charges it to "Drone prototype"
- **THEN** the booking is rejected with "Drone prototype: budget exceeded (remaining 10.00)"

#### Scenario: Overdrawn project
- **GIVEN** "Drone prototype" has 10.00 remaining and may be overdrawn
- **WHEN** "jdoe" books with total 12.00 and charges it to "Drone prototype"
- **THEN** the booking is saved and "Drone prototype" shows remaining -2.00

### Requirement: Changing a charged booking
When a charged booking is changed, its amount SHALL follow the recomputed total and the change SHALL be checked against the budget without the booking's previous amount. Holders of "Book for others" SHALL also change the project and the purpose or remove the charge; such changes SHALL be kept in the booking history.

#### Scenario: Longer booking within the budget
- **GIVEN** "Drone prototype" has 10.00 remaining and a charged booking of 12.00
- **WHEN** "assistant" extends the booking so that its total is 20.00
- **THEN** the booking is saved and "Drone prototype" shows remaining 2.00

### Requirement: Later project changes keep charges
Changing a project's period, budget, owner or members SHALL NOT change or remove existing charges; the rules SHALL apply to new charges and to changes of charged bookings.

#### Scenario: Member removed
- **GIVEN** "jdoe" has a booking charged to "Drone prototype"
- **WHEN** "office" removes "jdoe" from the members
- **THEN** the booking is still charged to "Drone prototype"

### Requirement: Viewing a project
Holders of "Manage projects", the owner and the creator SHALL view a project with all its charges and its history. Members SHALL view the project's data and budget and only their own charges. Others SHALL get "not found".

#### Scenario: Member sees own charges only
- **GIVEN** "jdoe" and "anna" are members of "Drone prototype" and each has a charged booking
- **WHEN** "jdoe" opens the project
- **THEN** the booking of "jdoe" is listed and the booking of "anna" is not

#### Scenario: Stranger
- **GIVEN** "ben" is neither owner, member nor creator of "Drone prototype" and holds no permission
- **WHEN** "ben" opens the project
- **THEN** "not found" is shown

### Requirement: Projects of deleted accounts
When an account is deleted, it SHALL be removed from the members of all projects. Projects it owns or created SHALL remain and show "deleted user". Charges SHALL remain as long as their booking or registration remains.

#### Scenario: Owner deleted
- **GIVEN** "prof" owns "Drone prototype"
- **WHEN** an administrator deletes "prof"
- **THEN** "Drone prototype" still exists and shows the owner "deleted user"
