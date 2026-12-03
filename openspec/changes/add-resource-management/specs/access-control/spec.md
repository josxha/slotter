# Spec Delta

## MODIFIED Requirements

### Requirement: Delete a role
Deleting a role SHALL remove it from all its members. Members SHALL keep the permissions of their other roles. Deleting SHALL be rejected while a resource uses the role for booking access, booking for others or a role schedule; the rejection SHALL name the resources.

#### Scenario: Delete role with members
- **GIVEN** role "Student assistant" with two members
- **WHEN** the role is deleted
- **THEN** the role no longer exists and neither member holds it

#### Scenario: Role used by a resource
- **GIVEN** "Laser cutter" is restricted to role "Laser"
- **WHEN** the role "Laser" is deleted
- **THEN** the deletion is rejected with the message that "Laser cutter" uses "Laser"
