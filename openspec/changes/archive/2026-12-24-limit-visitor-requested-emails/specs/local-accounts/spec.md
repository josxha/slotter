## MODIFIED Requirements

### Requirement: Registration with a used email
If the email is already used by another account as user name or email, registration SHALL NOT create an account and SHALL NOT reveal that the address is in use: the same confirmation page SHALL be shown, and the address SHALL get an email that a registration was attempted, limited as in account-emails, "Limit emails requested without sign-in".

#### Scenario: Register with a used email
- **GIVEN** an account with email "ben@example.org"
- **WHEN** a visitor registers "BEN@example.org"
- **THEN** no account is created, the confirmation page is shown and "ben@example.org" gets an email about the attempt
