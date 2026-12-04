# Event log

The event log shows what happened in Slotter: sign-ins, changes to roles and opening hours, email delivery failures and errors. Path: **Administration → Event log** (`/event-log`). Requires the permission "View event log".

## Use the list

- Events are listed newest first, 50 per page, in the instance time zone.
- Filter by date range, user, category and minimum level. Filters combine. The user filter matches events where the user acted or was affected.
- Expand an entry (button or click on the row) to see all details, e.g. which permissions were added to a role.
- The log is read-only.

## Retention

Events older than the configured retention (default 90 days) are deleted automatically. Events contain user names; see [Configuration](../operations/configuration.md#event-log).

## Rules

[event-log spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-event-log/specs/event-log/spec.md), [event log UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-event-log/specs/event-log-ui/spec.md).
