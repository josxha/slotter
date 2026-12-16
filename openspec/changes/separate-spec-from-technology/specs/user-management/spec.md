## MODIFIED Requirements

### Requirement: Account activity
Each account SHALL store its creation time and the time of its last activity. Last activity SHALL be set on each successful sign-in with any method and on authenticated requests, at most once per day per account. Accounts that existed before this requirement SHALL get 2026-12-06 as creation time and no last activity.

#### Scenario: Sign-in sets activity
- **WHEN** "jdoe" signs in
- **THEN** the last activity of "jdoe" is the sign-in time

#### Scenario: Remembered session
- **GIVEN** "jdoe" last signed in 20 days ago and stays signed in through "remember me"
- **WHEN** "jdoe" opens a page today
- **THEN** the last activity of "jdoe" is today

