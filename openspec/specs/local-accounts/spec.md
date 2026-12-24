# local-accounts Specification

## Purpose

Defines registration, sign-in, two-factor authentication and the own profile for accounts with a password stored in Slotter.

## Requirements

### Requirement: Self-registration
Visitors SHALL register a local account at `/account/register` with email, password, password confirmation and the user attributes editable by users (see user-attributes). The email SHALL become the user name. The account SHALL get the confirmation email (see account-emails) and SHALL NOT sign in before the address is confirmed.

#### Scenario: Register
- **WHEN** a visitor registers "anna@example.org" with a valid password
- **THEN** an account "anna@example.org" exists, a confirmation email is sent and the confirmation page is shown

#### Scenario: Sign in before confirming
- **GIVEN** "anna@example.org" registered and did not confirm the address
- **WHEN** she signs in with the correct password
- **THEN** the sign-in is rejected with the invalid sign-in message

### Requirement: Registration with a used email
If the email is already used by another account as user name or email, registration SHALL NOT create an account and SHALL NOT reveal that the address is in use: the same confirmation page SHALL be shown, and the address SHALL get an email that a registration was attempted, limited as in account-emails, "Limit emails requested without sign-in".

#### Scenario: Register with a used email
- **GIVEN** an account with email "ben@example.org"
- **WHEN** a visitor registers "BEN@example.org"
- **THEN** no account is created, the confirmation page is shown and "ben@example.org" gets an email about the attempt

### Requirement: Password rules
A password of a local account SHALL have at least 6 characters and contain a digit, a lowercase letter, an uppercase letter and a character that is neither letter nor digit. When users set their own password (registration, reset, change, set), it SHALL be at most 100 characters and the confirmation SHALL match. Violations SHALL be shown with each broken rule.

#### Scenario: Weak password
- **WHEN** a visitor registers with password "secret"
- **THEN** the registration is rejected naming the missing digit, uppercase letter and special character

### Requirement: Sign in with a local password
The sign-in page `/account/login` SHALL accept the user name or the email and the password. "Remember me" SHALL keep the user signed in across browser restarts until 14 days without a request pass; without it the session ends with the browser. Unknown names, wrong passwords and unconfirmed addresses SHALL get one invalid sign-in message. Wrong passwords SHALL NOT lock the account. The page SHALL link to password reset and, if registration is allowed, to registration and resending confirmation.

#### Scenario: Sign in with email
- **GIVEN** the local account "ben" with email "ben@example.org"
- **WHEN** the user enters "ben@example.org" and the correct password
- **THEN** "ben" is signed in

#### Scenario: Unknown user
- **WHEN** someone signs in as "nobody"
- **THEN** the invalid sign-in message is shown and a "sign-in failed" event with the entered name is recorded

### Requirement: Two-factor authentication
Local accounts SHALL be able to turn on two-factor authentication with an authenticator app at `/account/manage/two-factor-authentication`, get 10 one-time recovery codes, generate new codes, reset the authenticator key and turn it off. With it on, sign-in SHALL ask for a code from the app or a recovery code after the password. LDAP and OIDC accounts cannot use it (see oidc-sign-in, "Provider-managed profile fields").

#### Scenario: Sign in with a code
- **GIVEN** "ben" turned on two-factor authentication
- **WHEN** "ben" enters the password and a valid code from the app
- **THEN** "ben" is signed in

### Requirement: Lockout after wrong codes
5 wrong two-factor codes in a row SHALL lock the account for 5 minutes; a locked account SHALL see the lockout page `/account/lockout`.

#### Scenario: Locked after wrong codes
- **WHEN** "ben" enters 5 wrong codes in a row
- **THEN** "ben" sees the lockout page and cannot sign in for 5 minutes

### Requirement: Remember this machine
When entering a two-factor code, the user SHALL be able to choose "remember this machine"; later sign-ins on that browser SHALL NOT ask for a code until the user chooses "forget this browser" on the two-factor page.

#### Scenario: Remembered browser
- **GIVEN** "ben" chose "remember this machine" at the last sign-in
- **WHEN** "ben" signs in again on the same browser with the password
- **THEN** "ben" is signed in without a code

### Requirement: Profile page
`/account/manage` SHALL show the signed-in user's user name and full name read-only and the user attributes (see user-attributes, "Editing by the user").

#### Scenario: Attribute shown
- **GIVEN** attribute "department" is editable by users
- **WHEN** "ben" opens `/account/manage`
- **THEN** user name and name are read-only and "department" can be changed

### Requirement: Change email and password
Local accounts SHALL change the email at `/account/manage/email`; an address used by another account as user name or email SHALL be rejected; the new address SHALL take effect only after its confirmation link is opened (see account-emails). Local accounts SHALL change the password at `/account/manage/change-password` with the current password. Accounts managed by a directory or provider follow oidc-sign-in, "Provider-managed profile fields".

#### Scenario: Change email
- **WHEN** "ben" enters "ben.new@example.org" on the email page
- **THEN** a confirmation link is sent to "ben.new@example.org" and the email stays "ben@example.org" until it is opened

#### Scenario: Address used as a user name
- **GIVEN** the local account "ben" with email "ben@example.org" and an account with user name "carl@example.org"
- **WHEN** "ben" opens the confirmation link for "carl@example.org"
- **THEN** the page says the address is in use and the email of "ben" stays "ben@example.org"

#### Scenario: Change password
- **WHEN** "ben" enters the current and a new valid password
- **THEN** the new password works and the old one does not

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

### Requirement: Localized account pages
All texts of the sign-in, registration and profile pages SHALL be available in English and German.

#### Scenario: German sign-in page
- **GIVEN** the UI language is German
- **WHEN** a visitor who is not signed in opens `/account/login`
- **THEN** all labels are German

### Requirement: User name on email change
Confirming a new email SHALL NOT change the user name, except that a user name equal to the old email (case-insensitive) SHALL become the new email.

#### Scenario: User name stays
- **GIVEN** the local account "ben" with email "ben@example.org"
- **WHEN** "ben" opens the confirmation link for "ben.new@example.org"
- **THEN** the email of "ben" is "ben.new@example.org" and the user name is still "ben"

#### Scenario: User name follows the email
- **GIVEN** the local account "anna@example.org" with email "anna@example.org"
- **WHEN** "anna@example.org" opens the confirmation link for "anna.new@example.org"
- **THEN** user name and email of the account are "anna.new@example.org"

### Requirement: Turn off self-registration
The setting `Accounts:AllowRegistration` (default `true`) SHALL control self-registration. With `false`, `/account/register` and `/account/resend-email-confirmation` SHALL show the sign-in page instead, also for direct requests, and SHALL NOT create an account or send an email. Accounts created by administrators (see user-management) or on first OIDC sign-in (see oidc-sign-in) and sign-in with existing local accounts SHALL NOT be affected.

#### Scenario: Registration turned off
- **GIVEN** the setting `Accounts:AllowRegistration` is `false`
- **WHEN** a visitor who is not signed in opens `/account/register`
- **THEN** the sign-in page is shown

#### Scenario: Register while turned off
- **GIVEN** the setting `Accounts:AllowRegistration` is `false`
- **WHEN** a visitor registers "anna@example.org" with a valid password
- **THEN** no account "anna@example.org" exists and no email is sent

#### Scenario: No registration links
- **GIVEN** the setting `Accounts:AllowRegistration` is `false`
- **WHEN** a visitor who is not signed in opens `/account/login`
- **THEN** the page links to password reset but not to registration or resending the confirmation email

#### Scenario: Local sign-in still works
- **GIVEN** the setting `Accounts:AllowRegistration` is `false`
- **AND** the local account "ben" with email "ben@example.org"
- **WHEN** the user enters "ben@example.org" and the correct password
- **THEN** "ben" is signed in

### Requirement: Turn off local sign-in
The setting `Accounts:AllowLocalSignIn` (default `true`) SHALL control sign-in with a password stored in Slotter. With `false`, such passwords SHALL NOT sign anyone in, also not through the fallback to local accounts (see ldap-sign-in). Registration SHALL be off as with `Accounts:AllowRegistration` set to `false`. `/account/forgot-password` and `/account/reset-password` SHALL show the sign-in page and SHALL NOT send an email or change a password.

#### Scenario: Local password rejected
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **AND** the local account "ben" with email "ben@example.org"
- **WHEN** the user enters "ben@example.org" and the correct password
- **THEN** "ben" is not signed in

#### Scenario: No fallback to local accounts
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **AND** a local account "admin" that is not in the directory and the fallback is on
- **WHEN** "admin" signs in with the local password
- **THEN** "admin" is not signed in

#### Scenario: Registration off with local sign-in
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **WHEN** a visitor registers "anna@example.org" with a valid password
- **THEN** no account "anna@example.org" exists and no email is sent

#### Scenario: Password reset off
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **AND** the local account "ben" with email "ben@example.org"
- **WHEN** someone requests a password reset for "ben@example.org"
- **THEN** no email is sent

### Requirement: Local sessions end
While local sign-in is off, accounts with a password stored in Slotter that are still signed in from before SHALL be signed out at their next request, also on pages that are already open.

#### Scenario: Session from before the switch
- **GIVEN** "ben" signed in with a local password
- **AND** local sign-in was turned off afterwards
- **WHEN** "ben" opens `/account/manage`
- **THEN** the sign-in page is shown

### Requirement: Sign-in page without local sign-in
While local sign-in is off, `/account/login` SHALL NOT link to password reset, registration or resending the confirmation email. It SHALL show the user name and password form only while LDAP sign-in is enabled, and the OIDC provider's button while OIDC is enabled.

#### Scenario: Only the directory form
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **AND** `Ldap:Enabled` is true
- **WHEN** a visitor who is not signed in opens `/account/login`
- **THEN** the page shows the user name and password form but no link to password reset, registration or resending the confirmation email

### Requirement: No sign-in method left
The system SHALL refuse to start when `Accounts:AllowLocalSignIn` is `false` and neither OIDC nor LDAP sign-in is enabled, with a message naming the setting.

#### Scenario: Nobody could sign in
- **GIVEN** the setting `Accounts:AllowLocalSignIn` is `false`
- **WHEN** `Oidc:Enabled` and `Ldap:Enabled` are false
- **THEN** startup fails with a configuration error naming the setting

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

### Requirement: Authenticator app entry
The key offered when turning on two-factor authentication SHALL name the instance name (`App:Name`) as issuer and the account's email as account, so the authenticator app lists the entry under the instance name.

#### Scenario: Issuer is the instance name
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** local user "jdoe" opens `/account/manage/enable-authenticator`
- **THEN** the offered key names "Lab booking" as issuer
