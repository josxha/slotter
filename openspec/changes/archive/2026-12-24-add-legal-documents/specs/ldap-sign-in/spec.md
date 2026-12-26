## ADDED Requirements

### Requirement: Legal documents on first sign-in
When terms of use or a privacy policy are configured (see legal-documents) and a successful directory sign-in has no LDAP account yet, the system SHALL show `/account/confirm-legal-documents` with the same checkboxes as registration (see local-accounts). Only after the user ticks every shown checkbox SHALL it create the account, store the times and sign the user in. Leaving the page SHALL create no account. Existing accounts SHALL NOT be asked.

#### Scenario: New directory user confirms
- **GIVEN** terms of use are configured
- **WHEN** "jdoe" signs in through LDAP for the first time and accepts the terms of use
- **THEN** an LDAP account "jdoe" exists with the time of acceptance and "jdoe" is signed in

#### Scenario: New directory user does not confirm
- **GIVEN** terms of use are configured
- **WHEN** "jdoe" signs in through LDAP for the first time and submits the page without accepting the terms of use
- **THEN** no account "jdoe" exists and the checkbox shows an error

#### Scenario: Existing directory user is not asked
- **GIVEN** terms of use are configured
- **AND** the LDAP account "jdoe"
- **WHEN** "jdoe" signs in
- **THEN** "jdoe" is signed in without the confirmation page

## MODIFIED Requirements

### Requirement: Account from the directory
On each successful directory sign-in the system SHALL create the account (login method LDAP) on first sign-in, or update it, with first name, last name, email and mapped attributes from the directory; the email SHALL count as confirmed. Empty directory values SHALL clear the stored values. If a local or OIDC account already has the user name, the sign-in SHALL be rejected and that account SHALL stay unchanged.

#### Scenario: First sign-in
- **WHEN** "jdoe" signs in through LDAP for the first time
- **THEN** an LDAP account "jdoe" with the directory's name and email exists

#### Scenario: Name changed in the directory
- **GIVEN** the LDAP account "jdoe" has last name "Doe" and the directory now has "Smith"
- **WHEN** "jdoe" signs in
- **THEN** the account has last name "Smith"

#### Scenario: Local account with the same name
- **GIVEN** a local account "jdoe"
- **WHEN** directory user "jdoe" signs in through LDAP
- **THEN** the sign-in is rejected and the local account is unchanged
