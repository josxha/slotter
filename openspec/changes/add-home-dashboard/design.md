## Context

`BookingService.GetMineAsync` lists the user's bookings that have not ended. `EventRegistrationService.GetOverviewAsync` lists the events a user may view with the user's registration status. Visitors have no events query.

## Decisions

- Agenda list instead of a calendar grid (Joscha 2026-12-06): it shows the next items at a glance, works on phones and needs no extra package. Exact times and capacity stay in the booking calendar.
- Period: today and the next 27 days (4 weeks). Items that started before today and have not ended are listed under today.
- Sources stay with their services; `HomeService` only combines them, and `HomeAgenda` (free of EF Core) groups and sorts, so it can be unit-tested.
- Events: "registered" for registrations with status registered; "open" for events without own registration that the user may view. Cancelled or completed own registrations are left out.
- Visitors see events with registration on and access "all signed-in users" that have not started. Events restricted to roles are not shown, since the roles of a visitor are unknown. Shown: name, time and free places; no participants.
- Action buttons for visitors link to sign-in with `ReturnUrl`, so the target page opens after sign-in.
