## MODIFIED Requirements

### Requirement: Create form
The page SHALL offer "New user" with fields user name, email, first name, last name, one field per defined attribute, a role selection (only with "Manage roles"; only roles the user holds can be selected, every role for members of `Administrator`), and a choice "Send invitation" (default) or "Set password"; "Set password" shows the password field. A hint SHALL state that the invitation asks the user to set a password.

#### Scenario: Create with invitation
- **WHEN** the user fills user name and email, keeps "Send invitation" and saves
- **THEN** the account is created and the message states that the invitation was sent
