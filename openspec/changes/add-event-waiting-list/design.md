## Context

`EventRegistration` has one row per event and user (unique index), status `Registered` or `Cancelled` stored as text (max 16), answers, fee, culture and reminder flag. Registering again reuses the row. `EventRegistrationRules` decides who may register, cancel and remove; `EventRegistrationService` runs each operation in one transaction under `WriteLock`. `EventService` saves, cancels and deletes events. `RegistrationAnonymizer` handles account deletion; `BookingReminderService` shows the pattern for a per-minute background job.

## Goals / Non-Goals

**Goals:**

- Waiting list for every scheduled event with places, promotion in the same transaction that frees a place.
- No schema migration; backups keep their columns.

**Non-Goals:**

- Per-event switch, maximum length, offers that a user must accept within a time limit.
- Waiting-list entries in the event history or on the home page agenda.

## Decisions

- **Entries are registrations.** New status values `Waiting` (on the list) and `WaitingEnded` (left, removed or ended). The entry reuses answers, fee, culture, reminder flag, `CancelledAt`/`CancelledById`/`CancellationReason`. Promotion sets `Registered`, `RegisteredAt` and `ScheduledAt` to now and keeps the rest. Alternative (separate table) rejected: duplicates answers, fee and deletion logic and needs a copy on promotion.
- **Order:** `RegisteredAt` of `Waiting` rows is the time of joining; position = count of `Waiting` rows of the event with an earlier `RegisteredAt` (ties by id) + 1. Joining again resets it.
- **Joining** reuses the user's row like registering again: answers, fee, culture, reminder flag replaced; paid and completed marks reset. `RegisterProblem` stays; a new `JoinWaitingListProblem` returns null only when `RegisterProblem` returns `NoPlacesLeft` and the user is not waiting. New problem codes `PlacesLeft`, `AlreadyWaiting`, `NotWaiting`.
- **Promotion:** one method `PromoteAsync(db, eventId, ct)` called inside the transaction of own cancellation, removal, event save with more or no places, and account deletion. It loads `Waiting` rows in order, skips deactivated accounts and registers as many as places are free. Emails and business events are sent after the commit, like today.
- **Ending at the start:** `WaitingListService` (BackgroundService, every minute) ends `Waiting` rows of events with `Start <= now`. Turning registration off and cancelling an event end them in `EventService` in the same transaction. Deleting an event cascades.
- **Account deletion:** `RegistrationAnonymizer` deletes the user's `Waiting` and `WaitingEnded` rows, then promotes for upcoming events whose place was freed. Data cleanup deletes `Waiting` and `WaitingEnded` rows of affected events in both modes.
- **Counts:** "registered participants" and free places count only `Registered`, so existing queries need a status filter check; waiting counts are added to `EventPageInfo`, `EventOverviewItem` and the manage list item.
- **Emails:** new `EmailTypes` `WaitingListJoined`, `WaitingListPromoted`, `WaitingListEnded`, `WaitingListRemoved`, each with resx subject, body and action (en, de) and a default template. Joined, promoted and ended use the stored culture; removed uses the request culture. Cancelling an event sends `WaitingListEnded` with the event's reason. Promotion sends the responsible user the existing registration notice.
- **Event log:** new types `WaitingListJoined` and `WaitingListLeft` (detail: left, removed, ended; actor and reason). Promotion records `RegistrationCreated` with a `FromWaitingList` detail flag rendered by its template.
- **Event moved:** waiting users get the existing period-changed email (`EmailTypes.EventMoved`) in the request culture, sent with the participants' emails (Joscha).
- **Backups:** status values are text, columns unchanged; the snapshot test stays green. Restoring an older backup is unaffected. Restoring a newer backup on an older Slotter is not supported anyway.

## Risks / Trade-offs

- [Existing queries treat every non-`Registered` row as cancelled] → Audit all `EventRegistrationStatus` uses; participant list "show cancelled" must exclude `WaitingEnded`; tests per query.
- [Promoted users may no longer hold the access role] → Accepted: like registered participants, entries are not rechecked when access changes.
- [Ending at the start runs up to one minute late] → Promotion and registration already reject after the start, so a late end changes only when the email is sent.
- [PR 176 (event templates) changes `EventService` and the event form] → Implement after it is merged.
