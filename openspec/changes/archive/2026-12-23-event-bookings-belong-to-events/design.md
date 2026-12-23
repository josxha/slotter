## Context

`BookingService.SyncEventBookingsAsync` creates one booking per used instance with `UserId` = responsible user and moves bookings when the responsible user changes. `UserId` is already nullable (deleted accounts). Code that relies on the event booking's `UserId`: `GetMineAsync` (My bookings, agenda), the open rule (`booking.UserId == actor.UserId`), user feedback, `BookingDeletionParticipant`, the anonymizer and the "All bookings" user column. `HomeService` drops overview events the user holds a booking for. `EventRegistrationRules.CanView` does not know the responsible user.

## Goals / Non-Goals

**Goals:**
- Event bookings have `UserId = null`; the event stands in for the user wherever a booking shows its user.
- One agenda item per scheduled event the user is responsible for.

**Non-Goals:**
- Listing responsible events on `/events` (the overview keeps its rules).
- Changing the event save checks (access, self-booking, opening hours stay evaluated for the responsible user).

## Decisions

- **`UserId = null` for event bookings** instead of a separate "owner" flag. The event link (`EventId`) already identifies them; a null user keeps them out of every per-user query without extra filters. Alternative: keep `UserId` and filter `EventId == null` in each per-user query; rejected, every new per-user query would need to remember the filter.
- **Migration** sets `UserId` to null for bookings with an `EventId`, through `migrationBuilder.Sql` with one `UPDATE`; EF Core offers no operation for a conditional data update.
- **Responsible user rights on event bookings** are derived from the event: the open rule and the user feedback rule check `booking.Event.ResponsibleUserId == actor` for event bookings. The completion feedback "by the user" stores the responsible user as the acting user, as today.
- **Responsible events in the agenda** come from a new `EventRegistrationService.GetResponsibleAsync(user, until)`: scheduled events with `ResponsibleUserId` = user that have not ended and start before `until`. A new `AgendaKind.Responsible`, ordered between `Booking` and `Registered`, shows the label "Responsible" / "Verantwortlich", not highlighted, with free places when the event has places. Overview entries for the same event are dropped.
- **View rule:** `RegistrationUserState` gets `IsResponsible` (per event, like `Registration`); `CanView` allows it. Single-event checks set it; the overview keeps it false.
- **Bookings on the event page:** `BookingService.GetEventBookingsAsync` returns the event's active bookings the actor may open (same rule as the details page); the event page lists them under "Bookings" when there are any. This is the responsible user's way to the details page, since their calendar entry opens the event.
- **Free places in the agenda:** shown for responsible events only with registration on.
- **Account deletion:** `BookingDeletionParticipant` no longer sees event bookings (no user); events keep their bookings as before.

## Risks / Trade-offs

- [A started responsible event appears under today until it ends, unlike open events] → Same rule as bookings; intended, the responsible user runs it.
- [Text search of "All bookings" on user fields no longer finds event bookings by the responsible user's name] → Accepted; the resource filter and the event page still find them.

## Migration Plan

- Migration runs at start. Rollback is not supported (no downgrade); `Down` does nothing. Restoring users from `Events.ResponsibleUserId` would be wrong for bookings anonymized by data cleanup and for cancelled bookings of an earlier responsible user.
