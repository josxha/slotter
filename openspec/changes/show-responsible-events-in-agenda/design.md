## Context

`HomeService.GetAgendaAsync` builds the agenda from `BookingService.GetMineAsync` (own bookings, event bookings included) and `EventRegistrationService.GetOverviewAsync` (events the user may view). It drops overview events the user holds a booking for, so a responsible user sees one booking per used resource. The overview only contains events with registration on or with an own registration, and `EventRegistrationRules.CanView` does not know the responsible user.

## Goals / Non-Goals

**Goals:**
- One agenda item per scheduled event the user is responsible for, linking to `events/{id}`.
- The responsible user can open that link.

**Non-Goals:**
- Listing responsible events on `/events` (the overview keeps its rules).
- Changing how event bookings appear on `/bookings` or in the calendar.

## Decisions

- **Responsible events come from events, not bookings.** A new `EventRegistrationService.GetResponsibleAsync(user, until)` returns scheduled events with `ResponsibleUserId` = user that have not ended and start before `until`. Deriving them from bookings would miss events without used resources.
- **Event bookings are filtered out** in `HomeService` (`b.Event is null`). Event bookings always belong to the responsible user, so the responsible query covers them.
- **New `AgendaKind.Responsible`**, ordered between `Booking` and `Registered`. The item shows the kind label like the others ("Responsible" / "Verantwortlich"), not highlighted, and shows the free places when the event has places. The overview entry for the same event (registered or open) is dropped so the event is listed once.
- **View rule:** `RegistrationUserState` gets `IsResponsible` (per event, like `Registration`), and `CanView` allows it. `EventRegistrationService` sets it where it builds the user state for one event (event page, registration checks). The overview keeps `IsResponsible = false` and its query unchanged.

## Risks / Trade-offs

- [A started responsible event appears under today until it ends, unlike open events] → Same rule as bookings today; intended, the responsible user runs it.
