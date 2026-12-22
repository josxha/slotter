# Data cleanup

Delete or anonymize data that is no longer needed, for example to keep personal data only as long as necessary. It is found under **System → Data cleanup** with the permission "Clean up data".

![Data cleanup page with one section per data type](../images/screenshots/data-cleanup.png){ .screenshot }

Each section has its own date; only records before that date are affected:

| Section | Records |
|---|---|
| Inactive accounts | Accounts without activity since the date. Administrators and your own account are excluded. |
| Bookings | Bookings that ended before the date. |
| Events | Events that ended before the date, with their registrations. |
| Blocks | Blocks that ended before the date. |
| Material sales | Sales and internal use recorded before the date. The stock does not change. |
| Event log | Entries recorded before the date. |

**Anonymize** removes the personal data and keeps the rest for statistics, e.g. resource, period and price of a booking. **Delete** removes the records. Each section shows how many records are affected before you confirm. A cleanup cannot be undone and is recorded in the [event log](event-log.md).

## Rules

[Data cleanup spec](https://github.com/josxha/slotter/blob/main/openspec/specs/data-cleanup/spec.md), [data cleanup UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/data-cleanup-ui/spec.md).
