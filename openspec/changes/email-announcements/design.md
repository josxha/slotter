## Context

Announcements are saved by the announcement service and shown on the home page. Emails go through `IEmailService` with an `EmailTypes` constant and resx templates. Accounts store `LastActivityAt` (sign-in and authenticated requests, once per day).

## Decisions

- **Recipients**: one query over accounts (not deactivated, with email; role filter for "Selected roles"), with the activity filter as `LastActivityAt >= cutoff OR EXISTS booking for the user with CreatedAt >= cutoff OR EXISTS registration marked completed for an event that ended >= cutoff`. Events attended = registration marked "completed" (the only attendance record).
- **Sending**: after the announcement is saved, in the same request, one email per recipient through `IEmailService` (failures are recorded by the email service and do not fail the save). The announcement stores `EmailSentAt` and the recipient count. Alternative: queue and background service → no queue exists yet; a few hundred emails per announcement are acceptable inline, the save does not wait for the result per AGENTS.md rules (failed send returns false).
- **Language**: the email uses the UI language of the sending staff member's request, since accounts store no language preference. Text and title are shown as entered.
- **Event log**: type `AnnouncementSent` with title and recipient count.

## Risks / Trade-offs

- [Many recipients make the save slow] → send after the response via a fire-and-forget task with its own scope; recorded result in the event log. Decision taken during implementation if inline sending exceeds a few seconds in tests with 500 recipients.
