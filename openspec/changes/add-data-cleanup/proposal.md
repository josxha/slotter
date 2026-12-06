## Why

Operators must not keep personal data longer than needed (data minimization, storage limitation). Slotter keeps bookings, registrations, blocked times, events and accounts forever; only the event log has a retention period. Deleting an account with "keep bookings" removes the user link but leaves notes, attribute values and history on the bookings, and it deletes registrations that are useful for usage statistics.

## What Changes

- Keeping a deleted account's data means anonymizing it: past bookings and past registrations stay for statistics and show "deleted user"; notes, attribute values, answers, cancellation reasons and booking history are removed. Upcoming bookings and registrations are deleted. Event log entries and event history show "deleted user" instead of its name. Self-service account deletion does the same.
- Accounts store the time of their last activity (sign-in or use of the app, updated at most once a day) and their creation time.
- New page `/data-cleanup` with the new permission "Clean up data"; accounts also need "Manage users", the event log "View event log". Each section has a cutoff date (default one year ago), shows how many records are affected and deletes only after confirmation:
  - inactive accounts (last activity before the cutoff), with keep (anonymize) or delete of owned data
  - bookings that ended before the cutoff: anonymize or delete
  - events that ended before the cutoff: anonymize registrations and event bookings or delete the events
  - blocked times that ended before the cutoff: delete
  - event log entries before the cutoff: delete
- Each cleanup is recorded in the event log with section, cutoff and count.
- The user list shows the last activity.
- Cleanup runs through one service that takes a cutoff, so a scheduled job can call it later.

Out of scope: automatic scheduled cleanup, data export for data subject requests, files outside the database.

## Capabilities

### New Capabilities

- `data-cleanup`: permission, sections, cutoff, preview, anonymize and delete rules, exclusions, event log entry.
- `data-cleanup-ui`: page, navigation entry, confirmation dialog.

### Modified Capabilities

- `user-management`: account deletion anonymizes kept data; account activity times.
- `user-management-ui`: user list shows last activity; delete dialog wording.
- `bookings`: kept bookings of deleted accounts are anonymized.
- `event-registration`: registrations of deleted accounts are kept anonymized for past events.
- `event-log`: names of deleted accounts are replaced, also in details.
- `events`: event changes in the log name the responsible field without user names; history shows "deleted user".

## Impact

- New columns `CreatedAt`, `LastActivityAt` on users; `EventRegistration.UserId` becomes nullable; migration.
- New `Slotter/DataCleanup` (service, rules, page); deletion participants for bookings, registrations and event log changed.
- New permission, event type and resx strings (en, de).
- Docs: new `docs/features/data-cleanup.md`, `users.md`, `docs/features/index.md`, `docs/index.md`, README; decision log entry.
