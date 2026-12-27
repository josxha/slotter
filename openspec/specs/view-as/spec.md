# view-as Specification

## Purpose

Lets a user see Slotter with the permissions and access of chosen roles or of another user, to check roles, resources, opening hours and events without a second account, without gaining any permission.

## Requirements

### Requirement: View permissions
The permission "View as roles" SHALL allow viewing Slotter as roles; "View as users" SHALL allow viewing Slotter as another user. A view SHALL be started only by a signed-in user who holds the matching permission and is not already in a view.

#### Scenario: Without permission
- **GIVEN** "jdoe" holds "Manage roles" but not "View as roles"
- **WHEN** "jdoe" starts a view as role "Student assistant"
- **THEN** the view is rejected

#### Scenario: No view inside a view
- **GIVEN** an administrator views Slotter as administrator "anna"
- **WHEN** the administrator starts a view as role "Student assistant"
- **THEN** the view is rejected

### Requirement: View as roles
A view as roles SHALL hold one or more selected roles and `Signed-in users`, and no other role. Permissions, booking access, role schedules, option values, event registration access and announcements SHALL follow these roles as for a user who holds exactly them. Everything else SHALL stay the viewer's, such as name, own bookings and registrations.

#### Scenario: Permissions of several roles
- **GIVEN** role "A" holds "Manage opening hours" and role "B" holds "View bookings"
- **AND** an administrator views Slotter as roles "A" and "B"
- **WHEN** the administrator opens `/opening-hours`
- **THEN** the page is shown
- **AND** the navigation has no "Roles" entry

#### Scenario: Restricted resource
- **GIVEN** "Laser cutter" is restricted to role "Laser"
- **AND** an administrator views Slotter as role "Student assistant", which does not grant access to "Laser cutter"
- **WHEN** the administrator opens `/book`
- **THEN** "Laser cutter" is not offered

#### Scenario: Permission of the role for signed-in users
- **GIVEN** `Signed-in users` holds "Book resources"
- **AND** an administrator views Slotter as role "Laser"
- **WHEN** the administrator opens `/book`
- **THEN** the page is shown

### Requirement: View as user
A view as user SHALL show Slotter as the selected user sees it: their roles, permissions, access, name, bookings, registrations, events and announcements. The viewed account SHALL be active and SHALL NOT be the viewer's own account.

#### Scenario: Own bookings of the viewed user
- **GIVEN** "anna" has a booking of "Laser cutter" tomorrow
- **AND** an administrator views Slotter as "anna"
- **WHEN** the administrator opens `/bookings`
- **THEN** the booking of "anna" is listed

#### Scenario: Deactivated account
- **GIVEN** the account "ben" is deactivated
- **WHEN** an administrator starts a view as "ben"
- **THEN** the view is rejected

### Requirement: No view beyond own permissions
A view SHALL be started only if the viewer holds every permission of each selected role, or every permission the viewed user holds (as in `access-control` for passing on roles). Thus only members of `Administrator` SHALL view as `Administrator` or as its members.

#### Scenario: Role with more permissions
- **GIVEN** "jdoe" holds "View as roles" but not "Manage opening hours"
- **WHEN** "jdoe" starts a view as role "Staff", which holds "Manage opening hours"
- **THEN** the view is rejected

#### Scenario: View as an administrator
- **GIVEN** "staff" holds every permission through a custom role but is not a member of `Administrator`
- **WHEN** "staff" starts a view as administrator "anna"
- **THEN** the view is rejected

### Requirement: No view with roles not held
Roles also grant access without permissions. A view SHALL hold a role (a selected role, or a role of the viewed user other than `Signed-in users`) only if the viewer is a member of it or may add members to it: holds "Manage role members" and every permission of the role. Members of `Administrator` SHALL view as every role.

#### Scenario: Role without permissions not held
- **GIVEN** "jdoe" holds "View as roles" and is not a member of role "Laser", which holds no permission
- **WHEN** "jdoe" starts a view as role "Laser"
- **THEN** the view is rejected

#### Scenario: Role without permissions held
- **GIVEN** "jdoe" holds "View as roles" and is a member of role "Laser", which holds no permission
- **WHEN** "jdoe" starts a view as role "Laser"
- **THEN** the view is started

#### Scenario: User with a role not held
- **GIVEN** "jdoe" holds "View as users" and "anna" is a member of role "Laser", which holds no permission
- **WHEN** "jdoe" starts a view as "anna"
- **THEN** the view is rejected

### Requirement: Actions in a view
While a view is active, actions SHALL be allowed and checked with the permissions and access of the view, as for the viewed user or a user who holds exactly the selected roles. In a view as user, changes SHALL be made in the viewed user's name, for example their own bookings, and emails SHALL be sent as if that user had acted.

#### Scenario: Book in a view as user
- **GIVEN** an administrator views Slotter as "anna", who may book "Laser cutter"
- **WHEN** the administrator books "Laser cutter" for tomorrow
- **THEN** "anna" has a booking of "Laser cutter" tomorrow

#### Scenario: Action beyond the view rejected
- **GIVEN** role "Staff" holds "Manage opening hours" but not "Manage roles"
- **AND** an administrator views Slotter as role "Staff"
- **WHEN** the administrator opens `/roles`
- **THEN** the access denied page is shown

### Requirement: Account pages hidden in a view
While a view is active, the account pages (profile, email, password, sign-in methods, two-factor authentication, calendar subscription, personal data, delete account) SHALL NOT be shown; they SHALL show the hint that they are not available while viewing as someone else. Calendar subscription links of the viewed user SHALL NOT be shown anywhere.

#### Scenario: Profile in a view
- **GIVEN** an administrator views Slotter as "anna"
- **WHEN** the administrator opens `/account/manage`
- **THEN** the hint that the page is not available while viewing as someone else is shown
- **AND** no data of "anna" is shown on the page

### Requirement: End of a view
A view SHALL end when the viewer ends it, signs out, or at the next page request or render after it is no longer allowed: the viewer is deactivated, deleted or loses the view permission, the viewed user is deactivated, deleted or holds a permission the viewer does not hold, the view holds a role the viewer may no longer hold, or a selected role is deleted. After the end the viewer SHALL use their own permissions again.

#### Scenario: Permission removed during a view
- **GIVEN** "jdoe" holds "View as roles" and "Manage role members" through role "Role checkers" and views Slotter as role "Student assistant"
- **WHEN** "View as roles" is removed from "Role checkers" and "jdoe" then opens `/`
- **THEN** the view has ended

#### Scenario: Sign out during a view
- **GIVEN** an administrator views Slotter as "anna"
- **WHEN** the administrator signs out
- **THEN** the visitor is not signed in

### Requirement: View events
The system SHALL record "view started" and "view ended" events (Information) with the viewer as actor and the viewed user as affected object or the selected roles in the details. "View ended" SHALL name the reason: ended, signed out or no longer allowed.

#### Scenario: View as user recorded
- **WHEN** an administrator starts a view as "anna"
- **THEN** an Information event "view started" with the administrator as actor and affected user "anna" is stored
