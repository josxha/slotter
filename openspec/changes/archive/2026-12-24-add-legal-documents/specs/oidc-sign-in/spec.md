## ADDED Requirements

### Requirement: Legal documents on first sign-in
When terms of use or a privacy policy are configured (see legal-documents) and no account is linked to the subject, the system SHALL show `/account/confirm-legal-documents` after the provider returns, with the same checkboxes as registration (see local-accounts). Only after the user ticks every shown checkbox SHALL it create the account, store the times and sign the user in. Leaving the page SHALL create no account. Linked accounts SHALL NOT be asked.

#### Scenario: New user confirms
- **GIVEN** terms of use are configured
- **AND** the setting `Legal:PrivacyPolicy:Url` is `https://example.org/privacy`
- **WHEN** a user without a Slotter account completes sign-in at the provider, accepts the terms of use and confirms the privacy policy
- **THEN** an account with login method `Oidc` exists with the times of acceptance and confirmation, and the user is signed in

#### Scenario: New user does not confirm
- **GIVEN** terms of use are configured
- **WHEN** a user without a Slotter account completes sign-in at the provider and submits the page without accepting the terms of use
- **THEN** no account exists, the user is not signed in and the checkbox shows an error

#### Scenario: Returning user is not asked
- **GIVEN** terms of use are configured
- **WHEN** a user signs in through OIDC whose subject is linked to an account
- **THEN** that account is signed in without the confirmation page

## MODIFIED Requirements

### Requirement: Account creation on first sign-in

When a user signs in through OIDC and no account is linked to the provider's subject (`sub`), the system SHALL create an account with login method `Oidc` and link it to the subject in one step, take user name, email, first name, last name and mapped custom attributes from the claims, mark the email as confirmed, and sign the user in. With legal documents configured, it SHALL do so only after the confirmation (see "Legal documents on first sign-in"). The first account SHALL become administrator.

#### Scenario: New user
- **WHEN** a user without a Slotter account completes sign-in at the provider
- **THEN** an account with login method `Oidc` and the mapped profile data exists, it is linked to the subject, and the user is signed in

#### Scenario: First account of the installation
- **WHEN** the database has no accounts and a user signs in through OIDC
- **THEN** the new account is member of role `Administrator`

#### Scenario: User name claim missing
- **WHEN** the user name claim is missing in the provider's response
- **THEN** the email claim is used as user name

#### Scenario: Linking fails
- **WHEN** the account is created but linking it to the subject fails
- **THEN** no account remains and the sign-in is rejected

#### Scenario: Unverified email
- **WHEN** the provider sends `email_verified` = false
- **THEN** the email claim is ignored: it is neither stored nor used as user name

#### Scenario: Neither user name nor email
- **WHEN** both the user name claim and the email claim are missing
- **THEN** no account is created, the user sees a sign-in error and a failed sign-in with reason `MissingClaims` is recorded
