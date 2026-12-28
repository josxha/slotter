# Design

## Context

- Waiting-list entries are `EventRegistration`s with status `Waiting` / `WaitingEnded` (no own table). `WaitingListService` (every minute) ends entries at the start and fills places freed outside a registration operation; `EventRegistrationService` promotes in the freeing transaction.
- Budget reservations and wallet payments of waiting entries are charges and wallet transactions on the waiting registration (change `add-user-wallet`).

## Goals / Non-Goals

**Goals:**
- Remove ordering, promotion and payments from the waiting list; notify all entries of free places.
- Keep the entry model, so backups, data cleanup and account deletion stay unchanged.

**Non-Goals:**
- Holding a free place for notified users, rate limits beyond one email per minute and event.

## Decisions

1. **Keep `EventRegistration` with `Waiting` status.** Entries keep the existing table and backup columns; answers, fee and payment fields stay empty for new entries. Alternative: a separate subscription table; rejected because backup, cleanup and deletion code already handle waiting registrations.
2. **Notify from a minute job.** Freeing operations (cancel, remove, expiry, fewer registrations than places after an event change) set `Event.FreePlaceNoticeDueAt`; `WaitingListService` sends one `WaitingListPlaceFree` email per active entry for each event with a due notice and free places, then clears the field and records `waiting list notified`. Places freed in one minute share one notice; a place taken again before the job runs sends nothing. Alternative: send in the freeing transaction; rejected to batch several freed places and keep emails out of user operations.
3. **Registering ends the entry.** `EventRegistrationService.RegisterAsync` reuses the user's waiting registration: status `Registered`, `RegisteredAt` = now, answers and payment from the form. No `waiting list left` email; the event log records "registered".
4. **Removed code.** Promotion in `EventRegistrationService` and `WaitingListService`, budget reservation and conversion, wallet payment and refund for waiting entries, positions in queries and pages, `WaitingListPromoted` email.
5. **Migration.** Existing waiting entries: release budget reservations (delete reservation charges), refund wallet payments with a `refund` transaction, clear answers. Done in a data migration step at startup in one transaction, recorded in the event log.

## Risks / Trade-offs

- [Notified users race for one place] → intended; the losers stay on the list and get the next notice.
- [Users with slow email lose against users who watch the page] → accepted; the event page shows free places live.
- [Repeated freeing and taking of a place sends many emails] → at most one per minute and event.
