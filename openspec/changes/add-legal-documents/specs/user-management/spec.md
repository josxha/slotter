## ADDED Requirements

### Requirement: Legal documents when accepting an invitation
Setting the first password through an invitation link SHALL require the checkboxes of registration (`local-accounts`) for the configured legal documents. Without them, the password SHALL NOT be set and the missing checkbox SHALL show an error. On success, both times SHALL be stored. Resetting an existing password SHALL NOT ask.

#### Scenario: Invitation without accepting
- **GIVEN** terms of use are configured
- **AND** "ben" was created with invitation
- **WHEN** "ben" opens the invitation link and enters a valid password without accepting the terms of use
- **THEN** "ben" has no password and the checkbox shows an error

#### Scenario: Invitation with accepted terms
- **GIVEN** terms of use are configured
- **AND** "ben" was created with invitation
- **WHEN** "ben" opens the invitation link, enters a valid password and accepts the terms of use
- **THEN** "ben" can sign in with that password and the time of acceptance is stored

#### Scenario: Password reset is not asked
- **GIVEN** terms of use are configured
- **WHEN** an administrator sends a set-password email to "ben"
- **THEN** the set-password page shows no terms of use checkbox
