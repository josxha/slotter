# ldap-sign-in Specification

## Purpose

Defines sign-in against an LDAP directory and how directory entries become and update accounts.

## Requirements

### Requirement: LDAP configuration
The system SHALL offer sign-in against one LDAP directory when `Ldap:Enabled` is true and `Ldap:Host` is set. Section `Ldap` SHALL configure connection (`Host`, `Port` 636, `UseSsl` true, `StartTls`, `TimeoutSeconds` 10), search (`BindDn`, `BindPassword`, empty = anonymous; `BaseDn`; `Filter`; `UserIdAttribute` `uid`), access (`RequiredGroup`, `FallbackToLocalWhenUserNotFound` true); values are defaults.

#### Scenario: Disabled
- **WHEN** `Ldap:Enabled` is false
- **THEN** sign-in checks only local accounts

### Requirement: LDAP attribute mapping
`Ldap:AttributeMapping` SHALL name the directory attributes for `FirstName` (default `givenName`), `LastName` (default `sn`) and `Email` (default `mail`), and in `Attributes` map user attribute keys (see user-attributes) to directory attributes.

#### Scenario: Student number from the directory
- **GIVEN** `Ldap:AttributeMapping:Attributes` maps "student-number" to "employeeNumber"
- **WHEN** "jdoe" signs in through LDAP
- **THEN** "student-number" of "jdoe" is the directory's "employeeNumber"

### Requirement: LDAP configuration validation
The start SHALL fail with a message naming the setting if LDAP is enabled without `Host` or `BaseDn`, `Port` is outside 1–65535, `UseSsl` and `StartTls` are both true, or `Ldap:AttributeMapping:Attributes` maps an attribute not defined in `Users:Attributes`.

#### Scenario: Both TLS modes
- **GIVEN** `Ldap:Enabled`, `Ldap:UseSsl` and `Ldap:StartTls` are true
- **WHEN** the application starts
- **THEN** the start fails with a message naming `Ldap:UseSsl` and `Ldap:StartTls`

### Requirement: Sign in with directory credentials
With LDAP enabled, the sign-in form SHALL first look up the entered name in the directory by `UserIdAttribute` or the email attribute, combined with `Filter` if set, and check the password against the directory. An empty password SHALL be rejected without contacting the directory. If `RequiredGroup` is set, the entry's `memberOf` SHALL contain that group DN (case-insensitive). A wrong password or a missing group membership SHALL be rejected with the same message as any invalid sign-in.

#### Scenario: Sign in with the user id
- **GIVEN** the directory has "jdoe" with mail "jdoe@example.org"
- **WHEN** "jdoe" signs in with the directory password
- **THEN** "jdoe" is signed in

#### Scenario: Sign in with the email
- **WHEN** the user enters "jdoe@example.org" and the directory password
- **THEN** "jdoe" is signed in

#### Scenario: Not in the required group
- **GIVEN** `Ldap:RequiredGroup` is set and "jdoe" is not a member
- **WHEN** "jdoe" signs in with the correct password
- **THEN** the sign-in is rejected with the invalid sign-in message

### Requirement: Fallback to local accounts
If the directory does not know the user, the system SHALL try the local accounts when `FallbackToLocalWhenUserNotFound` is true and reject the sign-in otherwise. If the directory cannot be reached, the system SHALL try the local accounts.

#### Scenario: Local administrator
- **GIVEN** a local account "admin" that is not in the directory and the fallback is on
- **WHEN** "admin" signs in with the local password
- **THEN** "admin" is signed in

#### Scenario: Directory down
- **GIVEN** the directory cannot be reached
- **WHEN** "jdoe" signs in
- **THEN** only a local account "jdoe" with that password can sign in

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

### Requirement: Directory email used by another account
If the directory email of an LDAP account is used by another account, the stored email SHALL stay unchanged and the sign-in SHALL succeed. A directory entry without email SHALL leave the account without email.

#### Scenario: Email used by another account
- **GIVEN** the LDAP account "jdoe" has email "jdoe@example.org" and the account "ben" has email "ben@example.org"
- **WHEN** the directory email of "jdoe" changes to "ben@example.org" and "jdoe" signs in
- **THEN** the sign-in succeeds and "jdoe" keeps "jdoe@example.org"

#### Scenario: Directory without email
- **GIVEN** the directory entry of "jdoe" has no `mail`
- **WHEN** "jdoe" signs in
- **THEN** the sign-in succeeds and the account has no email

### Requirement: Deactivated and locked LDAP accounts
Deactivated accounts follow user-management, "Deactivate an account"; with LDAP the deactivation message SHALL appear only after a correct directory password. A locked-out LDAP account SHALL see the lockout page.

#### Scenario: Deactivated
- **GIVEN** the LDAP account "jdoe" is deactivated
- **WHEN** "jdoe" signs in with the correct directory password
- **THEN** the sign-in is rejected with the message that the account is deactivated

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
