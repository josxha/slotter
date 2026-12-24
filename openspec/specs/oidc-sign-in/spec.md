# oidc-sign-in Specification

## Purpose

Sign-in through a configurable OpenID Connect provider, creation and update of the local account from the provider's claims, and protection of provider-managed profile data.

## Requirements

### Requirement: Configurable OIDC provider

The system SHALL offer sign-in through one OpenID Connect provider when `Oidc:Enabled` is true. Authority, client id, client secret, scopes, display name and the claim names for user name, email, first name, last name and for custom user attributes SHALL be read from the `Oidc` configuration section. The system SHALL use the authorization code flow. The system SHALL refuse to start when OIDC is enabled and authority or client id is missing.

#### Scenario: OIDC disabled
- **WHEN** `Oidc:Enabled` is false or missing
- **THEN** the login page shows no OIDC button and the OIDC callback path is not handled

#### Scenario: OIDC enabled
- **WHEN** `Oidc:Enabled` is true and authority and client id are set
- **THEN** the login page shows a button labeled with `Oidc:DisplayName` next to the local login form

#### Scenario: Incomplete configuration
- **WHEN** `Oidc:Enabled` is true and `Oidc:Authority` or `Oidc:ClientId` is empty
- **THEN** the application fails at startup with a message naming the missing setting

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

### Requirement: Linking by subject only

The system SHALL find the account of an OIDC user only by provider and subject. It SHALL NOT link an OIDC sign-in to an existing account through user name or email. If the user name or email from the claims is already used by another account, the system SHALL reject the sign-in.

#### Scenario: Returning user
- **WHEN** a user signs in through OIDC whose subject is linked to an account
- **THEN** that account is signed in, even if user name or email changed at the provider

#### Scenario: Local account with the same user name
- **WHEN** a user signs in through OIDC for the first time and a local or LDAP account has the same user name or email
- **THEN** no account is created or changed, the user sees a message to contact an administrator, and a failed sign-in with reason `AccountConflict` is recorded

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

### Requirement: Provider-managed profile fields

For accounts with login method `Oidc` or `Ldap`, the system SHALL NOT allow users or administrators to edit first name, last name or email in Slotter. These accounts have no local password: the system SHALL NOT offer changing, setting or resetting a password for them. Their sign-in does not ask for a second factor, so the system SHALL NOT offer setting up two-factor authentication for them; multi-factor authentication is the provider's or directory's job.

#### Scenario: Change email
- **WHEN** an OIDC user opens the email page of their account settings
- **THEN** the email is shown read-only with a note that it is managed by the provider

#### Scenario: Password pages
- **WHEN** an OIDC user opens the change password or set password page
- **THEN** the page shows that the password is managed by the provider and offers no form, and the account menu shows no password entry

#### Scenario: Two-factor authentication
- **WHEN** an OIDC user opens the two-factor authentication pages
- **THEN** the user is sent to the profile page with a note that two-factor authentication is managed by the provider, and the account menu shows no two-factor entry

#### Scenario: Forgot password
- **WHEN** someone requests a password reset for the email of an OIDC account
- **THEN** no reset email is sent and the page shows the same confirmation as for unknown addresses

#### Scenario: Administrator edits user
- **WHEN** an administrator edits an OIDC account in user management
- **THEN** first name, last name and email are read-only

### Requirement: Locked and deactivated accounts

An OIDC sign-in of a locked-out or deactivated account SHALL NOT sign the user in.

#### Scenario: Locked account
- **WHEN** a user whose account is locked out completes sign-in at the provider
- **THEN** the lockout page is shown, the profile is not updated, and a locked-out event with method `Oidc` is recorded

### Requirement: Sign-in events

The system SHALL record successful OIDC sign-ins and rejected OIDC sign-ins in the event log with method `Oidc`. A rejection by the provider (error response, cancelled sign-in) SHALL be recorded with reason `ProviderError` and show an error on the login page. Tokens and client secret SHALL NOT be recorded.

#### Scenario: Successful sign-in
- **WHEN** a user signs in through OIDC
- **THEN** a sign-in succeeded event with method `Oidc` and the user exists

#### Scenario: Provider returns an error
- **WHEN** the provider redirects back with an error
- **THEN** the login page shows an error and a failed sign-in with method `Oidc` and reason `ProviderError` is recorded

### Requirement: Direct sign-in through the provider
While OIDC is the only sign-in method (OIDC enabled, local sign-in off as in local-accounts, LDAP disabled), opening `/account/login` SHALL start sign-in at the provider directly and keep the return URL, without showing the sign-in page. When the sign-in page is opened with the error of a rejected sign-in, it SHALL show the error and the provider's button instead, so that users are not sent back to the provider in a loop.

#### Scenario: Page that needs an account
- **GIVEN** OIDC is the only sign-in method
- **WHEN** a visitor who is not signed in opens `/bookings`
- **THEN** the provider's sign-in page is shown
- **AND** after signing in at the provider the user is on `/bookings`

#### Scenario: Rejected sign-in
- **GIVEN** OIDC is the only sign-in method
- **WHEN** the provider redirects back with an error
- **THEN** the sign-in page shows the error and the provider's button and no local sign-in form

### Requirement: Signed-out page
While OIDC is the only sign-in method, logging out SHALL show `/account/signed-out` with a note that the user is signed out of Slotter and a way to sign in again, instead of returning to the previous page. Signing out of Slotter SHALL NOT end the session at the provider.

#### Scenario: Log out
- **GIVEN** OIDC is the only sign-in method
- **AND** "jdoe" is signed in through OIDC
- **WHEN** "jdoe" logs out
- **THEN** `/account/signed-out` is shown and "jdoe" is not signed in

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
