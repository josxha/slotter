## MODIFIED Requirements

### Requirement: Return to the list after saving
After a successful save, the forms for resources, resource groups, options, opening hours, users and blocks SHALL show the list of their kind together with the success message; a block with conflicting bookings SHALL show its page instead (see block-management-ui). Creating a role SHALL open the new role's page so members can be added; saving an existing role SHALL show the role list. A save with errors SHALL keep the form.

#### Scenario: Save a resource group
- **WHEN** a user saves the resource group "3D printers"
- **THEN** the resource group list is shown with a success message

#### Scenario: Create a role
- **WHEN** a user creates the role "Student assistant"
- **THEN** the page of "Student assistant" is shown with a success message

#### Scenario: Errors keep the form
- **WHEN** a user saves a resource without name
- **THEN** the form stays open with an error at the name
