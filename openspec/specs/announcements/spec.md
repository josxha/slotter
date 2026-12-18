# announcements Specification

## Purpose

Announcements: data, audience, visibility period, order and logging of short notes shown on the home page.

## Requirements

### Requirement: Announcement data
An announcement SHALL have a title (required, at most 200 characters), a text (required, at most 4000 characters, plain text with line breaks), an optional first and last day of visibility, a pin flag and an audience. The last day SHALL NOT be before the first day.

#### Scenario: Missing title
- **WHEN** a user saves an announcement without title
- **THEN** the save is rejected with the message that the title is required

#### Scenario: Last day before first day
- **WHEN** a user saves an announcement visible from 2027-03-10 until 2027-03-01
- **THEN** the save is rejected with the message that the last day is before the first day

### Requirement: Audience
The audience SHALL be one of "Everyone" (also visitors who are not signed in), "All signed-in users" or "Selected roles". With "Selected roles", at least one role SHALL be chosen, and the announcement SHALL apply only to holders of one of the roles. Deleting a role SHALL remove it from announcements; an announcement without remaining roles SHALL apply to nobody.

#### Scenario: Roles
- **GIVEN** an announcement for role "Staff"
- **WHEN** "jdoe" without "Staff" and "assistant" with "Staff" open the home page
- **THEN** only "assistant" sees the announcement

#### Scenario: Visitors
- **GIVEN** announcements "Closed on Friday" for everyone and "New resin" for all signed-in users
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** only "Closed on Friday" is shown

#### Scenario: Last role deleted
- **GIVEN** an announcement only for role "Staff"
- **WHEN** role "Staff" is deleted
- **THEN** the announcement applies to nobody

### Requirement: Visibility period
An announcement SHALL be shown from its first day to its last day inclusive, in the instance time zone. Without first day it SHALL be shown from creation; without last day it SHALL be shown until deleted.

#### Scenario: Not yet visible
- **GIVEN** an announcement visible from 2027-03-10
- **AND** today is 2027-03-09
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the announcement is not shown

#### Scenario: Last day included
- **GIVEN** an announcement visible until 2027-03-10
- **AND** today is 2027-03-10
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the announcement is shown

### Requirement: Order and new mark
Shown announcements SHALL be sorted pinned first, then by first day of visibility (creation day without first day), newest first. An announcement whose first day (or creation day) is at most 7 days ago SHALL be marked "New".

#### Scenario: Pinned on top
- **GIVEN** a pinned announcement from 2027-01-01 and an unpinned one from 2027-03-01
- **AND** today is 2027-03-02
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the pinned announcement is shown first, and only the one from 2027-03-01 is marked "New"

### Requirement: Log announcement changes
Creating, changing and deleting an announcement SHALL be recorded in the event log with the title.

#### Scenario: Created
- **WHEN** an authorized user creates "Closed on Friday"
- **THEN** the event log contains "Announcement created" with "Closed on Friday"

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
