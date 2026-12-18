## Context

Announcements are saved by the announcement service and shown on the home page. Emails go through `IEmailService` with an `EmailTypes` constant and resx templates. Accounts store `LastActivityAt` (sign-in and authenticated requests, once per day).

## Decisions

- **Recipients**: one query over accounts (not deactivated, with confirmed email, as for password reset, so a stranger's address registered by someone else gets nothing; role filter for "Selected roles"), with the activity filter as `LastActivityAt >= cutoff OR EXISTS booking for the user with CreatedAt >= cutoff OR EXISTS registration marked completed for an event that ended >= cutoff`. Events attended = registration marked "completed" (the only attendance record).
- **Sending**: after the announcement is saved, in the same request, one email per recipient through `IEmailService` (failures are recorded by the email service and do not fail the save). The announcement stores `EmailSentAt` and the recipient count. Alternative: queue and background service → no queue exists yet; a few hundred emails per announcement are acceptable inline. The save awaits the sends; a failed send returns false and does not fail the save.
- **Language**: the email uses the UI language of the sending staff member's request, since accounts store no language preference. Text and title are shown as entered.
- **Event log**: type `Announcements.Sent` with title and recipient count.

- **Count**: `EmailRecipients` and the event log count the emails the email service accepted; with email delivery disabled, "Send by email" is not offered, and the service attempts nothing and stores no send time, so the announcement does not show as sent.

## Risks / Trade-offs

- [Many recipients make the save slow] → sending stays inline after the save (no queue exists). If it gets too slow, move it to a background task with its own scope; the stored count and the event log entry stay the same.
- [SMTP server unreachable: each send waits for the timeout] → sending stops after 3 failures in a row; the stored count shows how many emails went out.
