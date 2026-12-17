## Context

`BookingPolicy.ChangeProblem` rejects every booking whose user is the actor with `OwnBookingCannotBeChanged` before it checks `IsStaff`. The details page and the edit page use the same check.

## Goals / Non-Goals

**Goals:**

- Staff change own bookings like bookings of other users.

**Non-Goals:**

- Cancellation rules. Staff cancel own bookings within the resource's cancellation deadline, as before.
- Changes by users without "Book for others".
- A second person checking changes staff make to their own bookings.

## Decisions

- "Book for others" grants "Book resources" in `PermissionStore.HasPermissionAsync` through `Permissions.GrantedBy`. Every check of "Book resources" (page policies, `/book`, home page, booking rules, calendar) goes through it, so no caller needs its own rule. Roles keep their stored permissions; role editing and passing on permissions are unchanged.

- `ChangeProblem` returns `OwnBookingCannotBeChanged` only for own bookings of non-staff actors. The code and its message stay for users without "Book for others", so they still learn to cancel and book again.
- The change is checked like a new booking with the actor as both booking user and user the booking is for, as the requirement already states. No separate path for own bookings.
- The change email still goes to the user the booking is for; it names no acting user when that user changed it.

## Risks / Trade-offs

- Staff can extend an own running booking. Accepted: the same rules apply as for bookings of other users, and the history records the change.
- Staff can move an own booking after the cancellation deadline, which frees the original slot like a late cancellation. Accepted for the same reason: staff may already do this for bookings of other users.
