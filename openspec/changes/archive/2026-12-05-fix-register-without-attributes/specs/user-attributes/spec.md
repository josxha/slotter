## MODIFIED Requirements

### Requirement: Attributes at registration
Self-registration SHALL show attributes editable by the user. Required ones SHALL be required. Without attribute definitions, registration SHALL show no attribute inputs and work as before.

#### Scenario: Required at registration
- **GIVEN** attribute "department" is required and editable by the user
- **WHEN** a person registers without a department
- **THEN** registration is rejected with an error at the department field

#### Scenario: No attributes configured
- **GIVEN** no attributes are defined
- **WHEN** a person registers with email and password
- **THEN** the account is created and no attribute inputs are shown
