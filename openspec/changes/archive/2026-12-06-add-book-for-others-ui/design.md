## Context

`BookingService.CreateAsync` and the rule check already handle a booking user who differs from the actor ("book for others", "book without access"). `GetBookableResourcesAsync` and `GetFormResourceAsync` take a `forUserId`. Free start times and free resources of a group were computed only for the actor.

## Decisions

- Free start times and free resources take `forUserId` and use the same `PartiesAsync` as the form methods: the target user's access and role schedules, with "book without access" overriding access. Offered times and the save check stay consistent for the other user.
- Changing the user resets the wizard to the resource step. Keeping a selection would need re-checking access, options and times step by step; the user change is rare and happens first.
- The user search reuses `UserSearch` (active users only) through `SearchBookingUsersAsync`, which returns nothing without "book for others".
- Page access stays "book resources", as in the current spec.

## Risks / Trade-offs

- Staff without "View bookings" cannot open the booking they just made for someone else; they land in the calendar.
