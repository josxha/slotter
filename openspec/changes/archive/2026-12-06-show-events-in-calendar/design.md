## Context

`BookingCalendarService` builds `CalendarEntry` records per booking and blocked instance. Bookings of other users show "Booked" unless the viewer holds "View bookings". Blocked times show "Blocked: {reason}"; the reason of an event's blocked time is the event name.

## Decisions

### D1 Event name for every viewer

The event name is not personal data and blocked time reasons are already shown to everyone, so event entries show the name without "View bookings". The responsible user's name is not shown on event bookings.

### D2 Link decided on the server

`CalendarEntry.EventId` is set only if the viewer may view the event; the page links to `events/{id}` then, else to `bookings/{id}` when `BookingId` is set (own booking, "View bookings" or administrator, as for other bookings; the details page shows the responsible user). When event registration adds a page for all users, only the permission check in the service changes.

### D3 Blocked entries of events

They show the event name like the event's bookings and keep the blocked style; the tooltip says "Blocked: {name}".
