## Context

Announcements are saved by the announcement service and shown on the home page. Emails go through `IEmailService` with an `EmailTypes` constant and resx templates. Accounts store `LastActivityAt` (sign-in and authenticated requests, once per day).

## Decisions

- **Recipients**: one query over accounts (not deactivated, with email; role filter for "Selected roles"), with the activity filter as `LastActivityAt >= cutoff OR EXISTS booking for the user with CreatedAt >= cutoff OR EXISTS registration marked completed for an event that ended >= cutoff`. Events attended = registration marked "completed" (the only attendance record).
- **Sending**: after the announcement is saved, in the same request, one email per recipient through `IEmailService` (failures are recorded by the email service and do not fail the save). The announcement stores `EmailSentAt` and the recipient count. Alternative: queue and background service → no queue exists yet; a few hundred emails per announcement are acceptable inline, the save does not wait for the result per AGENTS.md rules (failed send returns false).
- **Language**: the email uses the UI language of the sending staff member's request, since accounts store no language preference. Text and title are shown as entered.
- **Event log**: type `AnnouncementSent` with title and recipient count.

- **Count**: `EmailRecipients` and the event log count the emails the email service accepted; with email disabled nothing is sent and the count is 0.

## Risks / Trade-offs

- [Many recipients make the save slow] → sending stays inline after the save (no queue exists). If it gets too slow, move it to a background task with its own scope; the stored count and the event log entry stay the same.
