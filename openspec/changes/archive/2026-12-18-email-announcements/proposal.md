## Why

Announcements are shown only on the home page. Staff want to reach users who do not visit it, but not every account that ever existed (#56).

## What Changes

- When creating an announcement, staff can choose "Send by email" (off by default). The email goes once, when the announcement is saved, to the accounts in its audience.
- Optionally only to users active in the last N days: last activity (sign-in or use of the app), a booking for them or an attended event within that period.
- Only holders of "Manage announcements" create announcements, so only they send them (unchanged permission).
- Sending is recorded in the event log with the number of recipients.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `announcements`: new requirement "Announcement email".
- `announcements-ui`: new requirement "Email options in the form".

## Impact

- Announcement form and service, new email type `Announcement` (resx subject/body/action, en and de), new event type, recipient query over accounts, bookings and event registrations.
- New acceptance scenarios; `docs/features/` announcements page.
