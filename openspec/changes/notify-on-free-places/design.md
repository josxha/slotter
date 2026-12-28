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
2. **Notify from a minute job.** `Event.AnnouncedFreePlaces` stores the free places last announced, only while active users wait (otherwise null). The per-minute job of `EventRegistrationService` reads events with waiting users or a stored count without the write lock, computes their free places in memory with `EventRegistrationRules.AnnounceableFreePlaces` and takes the lock only if a count changed; if it rose, it sends one `WaitingListPlaceFree` email per active entry and records `waiting list notified`, then stores the new count. No freeing path (cancel, remove, expiry, more places, deleted accounts) needs its own code. Places freed in one minute share one notice; a place taken again before the job runs sends nothing. Alternatives: a due timestamp set by each freeing operation (misses paths such as deleted accounts); sending in the freeing transaction (no batching, emails inside user operations).
3. **Registering ends the entry.** `EventRegistrationService.RegisterAsync` reuses the user's waiting registration: status `Registered`, `RegisteredAt` = now, answers and payment from the form. No `waiting list left` email; the event log records "registered".
4. **Removed code.** Promotion in `EventRegistrationService` and `WaitingListService`, budget reservation and conversion, wallet payment and refund for waiting entries, positions in queries and pages, `WaitingListPromoted` email.
5. **Migration.** The schema migration clears answers and budget of all waiting entries and the fee of those without wallet transactions, and deletes stored templates of the removed email type `WaitingListPromoted`; the backup upgrade to format 21 does the same for answers and budget. Entries that paid from the wallet keep their fee as marker; the minute job refunds the payment once with a `refund` transaction (recorded in the event log) and clears the fee. Alternative: refunds in SQL; rejected because refunds need the wallet ledger, its payment snapshot and its event log entries.

6. **Scenario names.** OpenSpec keeps the scenario names of a MODIFIED requirement; scenarios whose content changed keep their names (e.g. "Leave and the next moves up", "Log a promotion", "Reserved by a waiting-list entry"). Their steps state the new behavior.

## Risks / Trade-offs

- [Notified users race for one place] → intended; the losers stay on the list and get the next notice.
- [Users with slow email lose against users who watch the page] → accepted; the event page shows free places live.
- [Repeated freeing and taking of a place sends many emails] → at most one per minute and event.
