## ADDED Requirements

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
