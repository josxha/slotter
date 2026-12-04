# Spec Delta

## MODIFIED Requirements

### Requirement: Permission to manage opening hours
Only signed-in users with the permission "manage opening hours" SHALL access the opening hours management pages and change schedules. A user SHALL have this permission if any of their roles holds it.

#### Scenario: Authorized user
- **GIVEN** a user who holds a role with the permission "manage opening hours"
- **WHEN** the user signs in and opens the opening hours page
- **THEN** the list of schedules is shown

#### Scenario: Unauthorized user
- **GIVEN** a signed-in user without the permission
- **WHEN** the user opens the opening hours page by URL
- **THEN** the access denied page is shown and the navigation shows no opening hours entry

#### Scenario: Anonymous user
- **WHEN** a visitor who is not signed in opens the opening hours page by URL
- **THEN** the visitor is redirected to the sign-in page
