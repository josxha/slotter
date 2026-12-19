# Event log

The event log shows what happened in Slotter: sign-ins, changes to bookings, resources, roles and other data, email delivery failures and errors. It is found under **System → Event log** with the permission "View event log".

- Entries are listed newest first. Filter them by period, user, category and level.
- Expand an entry to see its details, e.g. which permissions were added to a role.
- The log cannot be edited.

Entries are deleted automatically after a retention period the operator sets (default 90 days, see [Configuration](../get-started/configuration.md#event-log)). Older entries can be removed earlier with [Data cleanup](data-cleanup.md). When an account is deleted, its name is replaced by "deleted user".

## Rules

[Event log spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-log/spec.md), [event log UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-log-ui/spec.md).
