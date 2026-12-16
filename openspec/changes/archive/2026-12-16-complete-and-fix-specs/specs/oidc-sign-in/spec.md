## MODIFIED Requirements

### Requirement: Profile update on every sign-in

On every OIDC sign-in, the system SHALL overwrite user name, email, first name and last name of the account with the claims; a missing or empty claim SHALL leave the stored value unchanged. Mapped custom attributes SHALL be set to the claim value; a missing or empty claim SHALL clear the attribute, because the provider is its only source. A changed user name or email that collides with another account SHALL leave that field unchanged; the sign-in SHALL succeed.

#### Scenario: Name changed at the provider
- **WHEN** a linked user signs in and the provider returns a new last name
- **THEN** the account's last name is the new value after sign-in

#### Scenario: Name claim not released
- **WHEN** the provider does not return the first name claim
- **THEN** the stored first name stays unchanged

#### Scenario: Attribute claim no longer released
- **GIVEN** custom attribute `student-number` is mapped to claim `student_id` and stored as "123456"
- **WHEN** the user signs in and the provider returns no `student_id`
- **THEN** the account has no `student-number`

#### Scenario: Custom attribute from a claim
- **GIVEN** custom attribute `student-number` is mapped to claim `student_id`
- **WHEN** a user signs in and the provider returns `student_id` = "123456"
- **THEN** the account's `student-number` is "123456"

