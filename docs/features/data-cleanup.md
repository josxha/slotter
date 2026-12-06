# Data cleanup

Delete or anonymize data that is no longer needed, for example to keep personal data only as long as necessary. Path: **Administration → Data cleanup** (`/data-cleanup`). Needs the permission "Clean up data". The inactive accounts section also needs "Manage users", the event log section "View event log"; without them the section is not shown.

![Data cleanup page with one section per data type](../images/screenshots/data-cleanup.png){ .screenshot }

## Sections

Each section has its own date. Only records before that date are affected. The default date is one year before today.

| Section | Affected records | Anonymize | Delete |
|---|---|---|---|
| Inactive accounts | Accounts whose last activity (sign-in or use of Slotter) is before the date; accounts never active count from their creation. Administrators, your own account and accounts with permissions you lack are excluded. The date must be at least 30 days back. | Accounts are deleted; their past bookings and registrations stay anonymized. | Accounts are deleted with their bookings and registrations. |
| Bookings | Bookings, including cancelled ones, that ended before the date. Bookings of events go with their event. | User, booking user, note, booking fields and history are removed; resources, options, period, price and status stay. | Bookings are deleted. |
| Events | Events that ended before the date. | Participants, answers and cancellation reasons are removed from registrations; status, fee, payment and completion marks stay. The event's bookings are anonymized like in the bookings section. Name, description and cancellation reason of the event stay. | Events are deleted with registrations, history, bookings and blocked times. |
| Blocked times | Blocked times that ended before the date. Open-ended blocked times and blocked times of events are not affected. | – | Blocked times are deleted. |
| Event log | Entries recorded before the date. | – | Entries are deleted. |

Anonymized records show "deleted user".

## Run a cleanup

1. Set the date and, where offered, choose **Anonymize** or **Delete**. The section shows how many records are affected.
2. Select **Clean up** and confirm. The action cannot be undone.

Each cleanup is recorded in the [event log](event-log.md) with section, mode, date and number of records. No emails are sent.

## Deleting a single account

Deleting an account in [Users](users.md), or users deleting their own account, works the same way: kept past bookings and registrations are anonymized, upcoming bookings and registrations are removed, and the account's name is replaced by "deleted user" in the event log and the event history.

## Rules

[data-cleanup spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-data-cleanup/specs/data-cleanup/spec.md), [data cleanup UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-data-cleanup/specs/data-cleanup-ui/spec.md).
