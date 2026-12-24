## ADDED Requirements

### Requirement: Authenticator app entry
The key offered when turning on two-factor authentication SHALL name the instance name (`App:Name`) as issuer and the account's email as account, so the authenticator app lists the entry under the instance name.

#### Scenario: Issuer is the instance name
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** local user "jdoe" opens `/account/manage/enable-authenticator`
- **THEN** the offered key names "Lab booking" as issuer
