## ADDED Requirements

### Requirement: Accept the terms of use at registration
When terms of use are configured (see legal-documents), registration SHALL show an unchecked checkbox "I accept the terms of use" with a link to them. Registration without the checkbox SHALL fail with a message at the checkbox and SHALL NOT create an account or send an email. Slotter SHALL store when the account accepted. Accounts created by administrators SHALL have no acceptance time; LDAP and OIDC see ldap-sign-in and oidc-sign-in.

#### Scenario: Register without accepting
- **GIVEN** terms of use are configured
- **WHEN** a visitor registers "anna@example.org" with a valid password without accepting the terms of use
- **THEN** no account "anna@example.org" exists and the checkbox shows an error

#### Scenario: Register and accept
- **GIVEN** terms of use are configured
- **WHEN** a visitor registers "anna@example.org" with a valid password and accepts the terms of use
- **THEN** an account "anna@example.org" exists with the time of acceptance

#### Scenario: No terms configured
- **GIVEN** no `Legal` setting is set
- **WHEN** a visitor registers "anna@example.org" with a valid password
- **THEN** an account "anna@example.org" exists without a time of acceptance or confirmation

### Requirement: Confirm the privacy policy at registration
When a privacy policy is configured (see legal-documents), registration SHALL show an unchecked checkbox "I have read the privacy policy" with a link to it. Registration without the checkbox SHALL fail with a message at the checkbox and SHALL NOT create an account or send an email. Slotter SHALL store when the account confirmed. Accounts created by administrators SHALL have no confirmation time; LDAP and OIDC see ldap-sign-in and oidc-sign-in.

#### Scenario: Register without confirming the privacy policy
- **GIVEN** the setting `Legal:PrivacyPolicy:Url` is `https://example.org/privacy`
- **WHEN** a visitor registers "anna@example.org" with a valid password without confirming the privacy policy
- **THEN** no account "anna@example.org" exists and the checkbox shows an error

#### Scenario: Register with both checkboxes
- **GIVEN** terms of use are configured
- **AND** the setting `Legal:PrivacyPolicy:Url` is `https://example.org/privacy`
- **WHEN** a visitor registers "anna@example.org" with a valid password, accepts the terms of use and confirms the privacy policy
- **THEN** an account "anna@example.org" exists with the times of acceptance and confirmation

## MODIFIED Requirements

### Requirement: Personal data
`/account/manage/personal-data` SHALL let users download their personal data as a JSON file with the account's profile fields, links to external sign-ins, all stored attribute values (see user-attributes, "Search and personal data"), the authenticator key and the times the terms of use were accepted and the privacy policy was confirmed, if any. It SHALL let users delete their own account (see user-management, "Delete the own account"); accounts with a password SHALL confirm with it.

#### Scenario: Download
- **WHEN** "ben" downloads the personal data
- **THEN** a JSON file with the user name, email, names and attribute values of "ben" is downloaded

#### Scenario: Download with accepted terms
- **GIVEN** "ben" accepted the terms of use and confirmed the privacy policy at registration
- **WHEN** "ben" downloads the personal data
- **THEN** the JSON file contains the times "ben" accepted the terms of use and confirmed the privacy policy

#### Scenario: Wrong password on deletion
- **WHEN** "ben" confirms the deletion with a wrong password
- **THEN** the account remains and the page says the password is incorrect
