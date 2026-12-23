## MODIFIED Requirements

### Requirement: Role assignment
A role SHALL be assigned to zero or more users. A user SHALL hold zero or more roles. A user's permissions SHALL be the union of the permissions of all roles they hold, including `Signed-in users`.

#### Scenario: Union of permissions
- **GIVEN** role "A" with "Manage opening hours" and role "B" with "Manage roles"
- **WHEN** a user holds "A" and "B"
- **THEN** the user has both permissions

#### Scenario: No roles
- **GIVEN** `Signed-in users` holds no permission
- **WHEN** a signed-in user holds no other role
- **THEN** the user has no permission

#### Scenario: No assigned role
- **GIVEN** `Signed-in users` holds "Book resources"
- **WHEN** a signed-in user holds no other role
- **THEN** the user has exactly "Book resources"

## ADDED Requirements

### Requirement: Built-in role for signed-in users
A role `Signed-in users` SHALL always exist. Every signed-in user SHALL hold it, including accounts created later; visitors who are not signed in SHALL NOT. It SHALL have no permission until one is granted. Its permissions SHALL be changed like those of other roles. Its name SHALL NOT be changed, it SHALL NOT be deleted, and members SHALL NOT be added to or removed from it.

#### Scenario: Book without an assigned role
- **GIVEN** `Signed-in users` holds "Book resources"
- **AND** "Laser cutter" is bookable by all signed-in users
- **AND** "anna" registered a local account and holds no other role
- **WHEN** "anna" books "Laser cutter" for herself
- **THEN** the booking is saved

#### Scenario: Restricted resource stays restricted
- **GIVEN** `Signed-in users` holds "Book resources"
- **AND** "Laser cutter" is restricted to role "Laser"
- **WHEN** "anna", who does not hold "Laser", books "Laser cutter" for herself
- **THEN** the booking is rejected

#### Scenario: New account through OIDC
- **GIVEN** `Signed-in users` holds "View bookings"
- **WHEN** "jdoe" signs in through OIDC for the first time and another account exists
- **THEN** "jdoe" has "View bookings"

#### Scenario: Default without permission
- **WHEN** a new installation is set up or an existing one is updated
- **THEN** `Signed-in users` exists and holds no permission

#### Scenario: Visitor not signed in
- **GIVEN** `Signed-in users` holds "View bookings"
- **WHEN** a visitor who is not signed in opens `/bookings`
- **THEN** the sign-in page is shown

#### Scenario: Change rejected
- **WHEN** someone tries to delete or rename `Signed-in users`, or to add or remove a member
- **THEN** the change is rejected
