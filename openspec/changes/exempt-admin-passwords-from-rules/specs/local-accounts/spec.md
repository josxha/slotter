## MODIFIED Requirements

### Requirement: Password rules
A password that users set for their own local account (registration, reset, change, set, invitation link) SHALL have at least 6 characters and contain a digit, a lowercase letter, an uppercase letter and a character that is neither letter nor digit. It SHALL be at most 100 characters and the confirmation SHALL match. Violations SHALL be shown with each broken rule. Passwords set by an administrator follow user-management.

#### Scenario: Weak password
- **WHEN** a visitor registers with password "secret"
- **THEN** the registration is rejected naming the missing digit, uppercase letter and special character
