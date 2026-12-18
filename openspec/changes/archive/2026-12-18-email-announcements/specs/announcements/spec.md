## ADDED Requirements

### Requirement: Announcement email
A new announcement saved with "Send by email" SHALL be sent once by email to every active account with a confirmed email address in its audience: all accounts for "Everyone" and "All signed-in users", holders of a selected role for "Selected roles". With "only users active in the last N days" (1–3650), only accounts with last activity, a booking made for them (cancelled ones included) or an attended event in that period SHALL get it. Editing SHALL NOT send again.

#### Scenario: Email to a role
- **GIVEN** "assistant" holds "Staff" and "jdoe" does not
- **WHEN** an authorized user creates an announcement for role "Staff" with "Send by email"
- **THEN** "assistant" receives an email with the title and text
- **AND** "jdoe" receives no email

#### Scenario: Only active users
- **GIVEN** "jdoe" was last active 10 days ago and "ben" 200 days ago
- **WHEN** an authorized user creates an announcement for all signed-in users with "Send by email" for users active in the last 90 days
- **THEN** "jdoe" receives the email and "ben" does not

#### Scenario: Booking counts as activity
- **GIVEN** "ben" was last active 200 days ago and has a booking made for him 5 days ago
- **WHEN** an authorized user creates an announcement for everyone with "Send by email" for users active in the last 90 days
- **THEN** "ben" receives the email

#### Scenario: Deactivated account
- **GIVEN** "ben" is deactivated
- **WHEN** an authorized user creates an announcement for everyone with "Send by email"
- **THEN** "ben" receives no email

#### Scenario: No email by default
- **WHEN** an authorized user creates an announcement without "Send by email"
- **THEN** no email is sent

#### Scenario: Edit does not send again
- **GIVEN** an announcement that was sent by email
- **WHEN** an authorized user changes its text
- **THEN** no email is sent

#### Scenario: Sending logged
- **WHEN** an authorized user creates "Closed on Friday" with "Send by email" and 3 accounts receive it
- **THEN** the event log contains "Announcement sent" with "Closed on Friday" and 3 recipients

### Requirement: Announcement email content
The announcement email SHALL contain the title, the text and the visibility period. It SHALL be sent when the announcement is saved, also if the announcement becomes visible later.

#### Scenario: Visibility period in the email
- **WHEN** an authorized user creates an announcement visible from 2030-01-21 until 2030-01-25 with "Send by email"
- **THEN** "jdoe" receives the email at once, stating the visibility period 2030-01-21 – 2030-01-25
