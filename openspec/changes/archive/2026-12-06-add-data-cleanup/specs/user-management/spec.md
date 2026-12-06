## MODIFIED Requirements

### Requirement: Delete an account
An authorized user SHALL delete an account permanently. The caller SHALL choose whether data owned by the user is deleted or kept anonymized. Every registered deletion participant SHALL run with this choice inside the deletion; if one fails, nothing SHALL be deleted. Role memberships, logins and tokens SHALL always be deleted. Event log entries SHALL be kept (see event-log). The deletion SHALL be recorded as "account deleted" with the chosen option.

#### Scenario: Delete and keep data
- **WHEN** an administrator deletes "ben" and chooses to keep owned data
- **THEN** account "ben" no longer exists and each participant was called with "keep"

#### Scenario: Participant fails
- **GIVEN** a deletion participant throws
- **WHEN** an administrator deletes "ben"
- **THEN** account "ben" still exists and the error is reported

## ADDED Requirements

### Requirement: Delete the own account
Users deleting their own account under personal data SHALL get the same deletion as by an administrator, with owned data kept and every deletion participant run.

#### Scenario: Own account deleted
- **GIVEN** "ben" has a past booking
- **WHEN** "ben" deletes the own account under personal data
- **THEN** account "ben" no longer exists and the booking shows "deleted user"

### Requirement: Account activity
Each account SHALL store its creation time and the time of its last activity. Last activity SHALL be set on each successful sign-in with any method and on authenticated requests, at most once per day per account. Accounts that existed before this requirement SHALL get 2026-12-06 as creation time and no last activity.

#### Scenario: Sign-in sets activity
- **WHEN** "jdoe" signs in
- **THEN** the last activity of "jdoe" is the sign-in time

#### Scenario: Remembered session
- **GIVEN** "jdoe" last signed in 20 days ago and stays signed in with a persistent cookie
- **WHEN** "jdoe" opens a page today
- **THEN** the last activity of "jdoe" is today
