# Spec Delta

## MODIFIED Requirements

### Requirement: Delete a role
Deleting a role SHALL remove it from all its members. Members SHALL keep the permissions of their other roles. Deleting SHALL be rejected while a resource uses the role for booking access or a role schedule, or an option value is restricted to it; the rejection SHALL name the resources and option values.

#### Scenario: Delete role with members
- **GIVEN** role "Student assistant" with two members
- **WHEN** the role is deleted
- **THEN** the role no longer exists and neither member holds it

#### Scenario: Role used by a resource
- **GIVEN** "Laser cutter" is restricted to role "Laser"
- **WHEN** the role "Laser" is deleted
- **THEN** the deletion is rejected with the message that "Laser cutter" uses "Laser"

#### Scenario: Role used by an option value
- **GIVEN** the value "Resin" of "Material" is restricted to role "Resin trained"
- **WHEN** the role "Resin trained" is deleted
- **THEN** the deletion is rejected with the message that "Material: Resin" uses "Resin trained"
