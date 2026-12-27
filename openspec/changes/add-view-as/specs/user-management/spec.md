## MODIFIED Requirements

### Requirement: Account activity
Each account SHALL store its creation time and the time of its last activity. Last activity SHALL be set on each successful sign-in with any method and on authenticated requests, at most once per day per account. Requests in a view as a user (`view-as`) SHALL set the last activity of the viewer, not of the viewed user.

#### Scenario: Sign-in sets activity
- **WHEN** "jdoe" signs in
- **THEN** the last activity of "jdoe" is the sign-in time

#### Scenario: Remembered session
- **GIVEN** "jdoe" last signed in 20 days ago and stays signed in through "remember me"
- **WHEN** "jdoe" opens a page today
- **THEN** the last activity of "jdoe" is today

#### Scenario: View as user
- **GIVEN** "anna" was last active 10 days ago
- **WHEN** an administrator views Slotter as "anna" and opens `/bookings`
- **THEN** the last activity of "anna" is 10 days ago
