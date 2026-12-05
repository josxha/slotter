## MODIFIED Requirements

### Requirement: Create and edit a role
An authorized user SHALL create and edit a role in one form: name and one checkbox per permission with its description, grouped under the categories "Bookings", "Resources", "Users and roles" and "System". Validation errors SHALL be shown at the field and nothing SHALL be saved while errors exist. For `Administrator` the name and permissions SHALL be shown read-only.

#### Scenario: Create a role
- **WHEN** the user creates "Student assistant", checks "manage opening hours" and saves
- **THEN** the role is saved and a success message is shown

#### Scenario: Permissions by category
- **WHEN** the user opens the role form
- **THEN** "book for others" is listed under "Bookings" and "manage opening hours" under "Resources"

#### Scenario: Duplicate name
- **WHEN** the user saves a role with the name of an existing role
- **THEN** an error is shown at the name field and the entered values remain

#### Scenario: Administrator read-only
- **WHEN** the user opens `Administrator`
- **THEN** the name field and permission checkboxes are disabled and all permissions are checked
