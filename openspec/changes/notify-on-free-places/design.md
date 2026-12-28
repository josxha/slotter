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
2. **Notify from a minute job.** `Event.AnnouncedFreePlaces` stores the free places last announced. The per-minute job of `EventRegistrationService` compares it with the current free places of scheduled events that have not started; if there are more, it sends one `WaitingListPlaceFree` email per active entry and records `waiting list notified`, then stores the new count. No freeing path (cancel, remove, expiry, more places, deleted accounts) needs its own code. Places freed in one minute share one notice; a place taken again before the job runs sends nothing. Alternatives: a due timestamp set by each freeing operation (misses paths such as deleted accounts); sending in the freeing transaction (no batching, emails inside user operations).
3. **Registering ends the entry.** `EventRegistrationService.RegisterAsync` reuses the user's waiting registration: status `Registered`, `RegisteredAt` = now, answers and payment from the form. No `waiting list left` email; the event log records "registered".
4. **Removed code.** Promotion in `EventRegistrationService` and `WaitingListService`, budget reservation and conversion, wallet payment and refund for waiting entries, positions in queries and pages, `WaitingListPromoted` email.
5. **Migration.** Existing waiting entries carry a fee, answers, a budget reservation or a wallet payment. The same minute job releases them once, in its transaction: wallet payments are refunded with a `refund` transaction (recorded in the event log), fee, answers and budget are cleared. Restored backups of older versions are released the same way. The schema migration only adds the column and deletes stored templates of the removed email type `WaitingListPromoted`. Alternative: SQL data migration; rejected because refunds need the wallet ledger and its event log entries.

## Risks / Trade-offs

- [Notified users race for one place] → intended; the losers stay on the list and get the next notice.
- [Users with slow email lose against users who watch the page] → accepted; the event page shows free places live.
- [Repeated freeing and taking of a place sends many emails] → at most one per minute and event.
