## ADDED Requirements

### Requirement: Email options in the form
The form for a new announcement SHALL offer "Send by email" if email delivery is enabled, off by default, and with it "Only users active in the last N days" with the number of days. The form of an existing announcement SHALL NOT offer sending and SHALL show whether and when it was sent by email.

#### Scenario: Options for a new announcement
- **WHEN** an authorized user opens `/announcements/new`
- **THEN** "Send by email" is offered and off

#### Scenario: Sent announcement
- **GIVEN** an announcement that was sent by email
- **WHEN** an authorized user opens it
- **THEN** "Send by email" is not offered and the time of sending is shown
