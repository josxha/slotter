## MODIFIED Requirements

### Requirement: Permission for resource pages
The permission catalog SHALL contain "Manage resources". Only signed-in users holding it SHALL access the resource pages (`/resources`), group pages (`/resource-groups`) and option pages (`/resource-options`), each with `/new` and `/{id}`. Anonymous visitors SHALL be redirected to sign-in.

#### Scenario: Unauthorized user
- **GIVEN** a signed-in user without "Manage resources"
- **WHEN** the user opens the resource, group or option page by URL
- **THEN** the access denied page is shown

#### Scenario: Anonymous visitor
- **WHEN** a visitor who is not signed in opens the resource page by URL
- **THEN** the visitor is redirected to the sign-in page

### Requirement: Navigation entry
The administration navigation SHALL show "Resources", "Resource groups" and "Options" to users with "Manage resources".

#### Scenario: Without permission
- **GIVEN** a user whose only permission is "Manage roles"
- **WHEN** the user opens any page
- **THEN** the administration navigation shows "Roles" and none of the resource entries

