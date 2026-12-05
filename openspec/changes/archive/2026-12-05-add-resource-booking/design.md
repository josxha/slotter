# Design

## Context

- `ResourceService.CheckBookingAsync` checks one resource for a booking user and a target user: access, self-booking, booking for others, slot boundary, minimum duration, opening hours, options. It knows nothing about existing bookings.
- `Resource.Instances` (1–100) exists but is not used yet.
- Email is sent synchronously through `IEmailService`; templates are resx entries `Email_<Type>_Subject|Body|Action` rendered by `EmailTemplateRenderer` in the current UI culture. Decision 018 names reminders as the reason for a later outbox.
- `EventLogRetentionService` is the only hosted background service.
- `IUserDeletionParticipant` lets features delete or keep per-user data when an account is deleted.
- Times are local wall-clock times of `OpeningHours:TimeZone`.

## Goals / Non-Goals

**Goals:**
- Book one or more resources for one interval, with option values, price snapshot and note.
- No overbooking, also under concurrent requests.
- Confirmation and reminder emails.
- Cancel by the user until a per-resource deadline; change by staff.

**Non-Goals:**
- Calendar view of bookings.
- User selection for booking for others in the UI (the service takes a target user id; the separate change for booking for others adds the selection).
- Recurring bookings, participants, end reminders, ICS attachments, waiting lists, blocked periods.

## Decisions

### D1 One booking with several resources
`Booking` (Id, UserId, BookedById, Start, End, Note, CreatedAt, ScheduledAt, SendReminder, ReminderSentAt, Culture, CancelledAt, CancelledById, ChangedAt, ChangedById) with `BookingAttributeValue` (BookingId, Key, Position, Label, Type, Value, ValueLabel), `BookingItem` (Id, BookingId, ResourceId, ResourceName, PricePerHour) and `BookingItemValue` (BookingItemId, ValueId nullable, OptionName, ValueName, PricePerHour, PriceMode).
- Why: users book a machine and a second device for the same time; all or nothing keeps related resources together. Option values differ per resource, so they hang on the item.
- `UserId` and `BookedById` nullable FK with `SetNull` (kept bookings of deleted accounts). `ResourceId` FK with cascade; the booking service deletes bookings without items in the same transaction. `ValueId` FK with `SetNull`; names and prices are snapshots.
- Price per item = `PriceCalculator.PerHour` at booking time; total computed from duration, not stored.
- Alternative: one booking per resource with a shared group id. Rejected: confirmation and later cancellation would need group handling everywhere.

### D2 Conflict rule as pure function
`BookingConflicts.Check(instances, newStart, newEnd, existing)` in `Slotter/Bookings`, free of EF Core: sweep over start/end points of overlapping bookings (end exclusive), fail if the count at any point reaches `instances`. Returns the conflicting intervals for the message.
- Why: a simple "count overlapping bookings" rejects valid requests when overlapping bookings do not overlap each other (scenario "Instances free at every moment").
- No buffer time between bookings.

### D3 Concurrency
`BookingService.CreateAsync` runs the rule checks, the conflict query and the insert in one transaction started with `BEGIN IMMEDIATE` (SQLite write lock at the start), so a second writer waits until the first commits and then sees its booking.
- Why: SQLite has no row locks; a deferred transaction reads before the lock and both requests would pass the check.
- The rule check (`CheckBookingAsync`) reads roles and schedules on its own contexts before the transaction; only the conflict check must be inside.

### D4 Start not in the past
The current local time comes from `TimeProvider` converted to `OpeningHours:TimeZone`. A start is in the past if `Start + slot <= now`, with the shortest slot of the selected resources; the running slot stays bookable. No exception for administrators.
- Why: keeps the rule simple; a use that has just begun can still be recorded from the running slot.

### D5 Booking attributes from configuration
`Bookings:Attributes`: list of `{ Key, Label, Labels: { de: ... }, Type: Text|Checkbox|Select, Required, Url, MaxLength (Text, default 200), Choices: [ { Value, Labels } ] (Select) }`, bound to `BookingAttributeOptions` and validated on start like `Users:Attributes`. Values are stored in `BookingAttributeValues` with the label resolved in the booking's culture; checkbox values are `true`/`false`; select values store the choice value and its label.
- Why: same pattern as user attributes (decision 020): instance-specific, no admin page, no migration per field. Terms of use become a required checkbox with a link, so no separate terms setting is needed.
- Attributes apply to every booking, not per resource. Per-resource fields stay with options.
- Alternative: attributes managed on a page and assigned to resources. Rejected for now: needs a management UI, permissions and a migration path; configuration covers the known fields.

### D6 Payment information
"Paid via" is a required `select` booking attribute, so it is asked once per booking. Options stay for choices that change the price or need role access per resource (e.g. material).
- Why: payment applies to the whole booking, not to one resource; an option with price 0 would ask it per resource.

### D7 Emails
- Types `BookingConfirmation` and `BookingReminder` in `EmailTypes`; resx keys `Email_<Type>_Subject`, `_Body`, `_Action` and `_ActedBy`. Body placeholders: `{UserName}`, `{Interval}` and `{Details}`. `BookingEmailSender` builds `{Details}` with one line each for interval, resources with values, total, note and attributes, plus `Email_<Type>_ActedBy` ("Booked by", "Changed by", "Cancelled by") only if the acting user is not the recipient. Action link: `/bookings/{id}` rebased on `App:PublicUrl`.
- The confirmation is sent after the commit; its result does not change the response.
- Culture: `CultureInfo.CurrentUICulture.Name` of the booking request is stored in `Booking.Culture`. The reminder renders under this culture.
- Why: there is no per-user language preference yet (decision 018). The booking user's language is a reasonable proxy and the same for confirmation and reminder.

### D8 Reminder service
`BookingReminderService` (`BackgroundService`, `PeriodicTimer` 1 min) selects bookings with `SendReminder`, `CancelledAt` null, `ReminderSentAt` null, `Start > now`, `Start - lead <= now` and `ScheduledAt < Start - lead` (`ScheduledAt` = time the start was last set: creation, or a change of the start, which also resets `ReminderSentAt`). For each it first claims the reminder with `ExecuteUpdate` setting `ReminderSentAt` where the booking is still uncancelled, unsent and has the loaded `Start` and `ChangedAt`, and sends only if one row was updated. A claimed reminder counts as sent, also when the send fails. With email disabled it claims without sending, so due reminders are not sent after email is enabled. The lead time is read on every tick; 0 sends nothing.
- Why claim first: a change or cancellation during a slow send of another reminder is neither overwritten nor followed by a stale reminder.
- Why: polling with "not yet sent" survives downtime; an exact-minute match would skip reminders. Marking failed sends avoids repeating a mail every minute; the failure is in the event log.
- Lead time per instance, not per booking. Users can only switch the reminder off.
- Alternative: outbox table for all emails. Deferred; confirmation stays synchronous.

### D9 Pages and permissions
- `/book` and the nav entry "Book" (in `NavMenu`, not the admin group) with policy `BookResources`. Holders of only `BookForOthers` have no page to book for others until user selection exists, so they do not see an entry that would reject every resource.
- Live check: on each change of resource, date, times or values the page calls `BookingService.CheckAsync` (same code as save, without insert) and shows the issues per resource.
- `/bookings/{id}` with `[Authorize]`; the service returns null unless the user is the user the booking is for, the booking user, a holder of `BookForOthers` or an administrator.
- Resource list and option values for the form: `BookingService.GetBookableResourcesAsync(actor, forUserId)` and `GetFormResourceAsync(actor, id, forUserId, keepIfBooked)` apply the rules of `BookingRules.Check` for the user the booking is for: booking access and value roles of that user, ignored with `BookWithoutAccess`. `GetFormResourceAsync` returns null for a resource the form could not book, except one already on the edited booking.

### D10 Events and deletion
- Event `Booking.Created` (category `Bookings`, subject booking id, text with user, booking user, resources, interval).
- `BookingDeletionParticipant`: delete bookings of the user, or set `UserId`/`BookedById` to null.
- `ResourceService.DeleteAsync` deletes bookings that would have no item left in the same transaction; the cascade removes the items.
- `BookingService.DeleteResourceAsync` loads the upcoming, uncancelled bookings of the resource, calls `DeleteAsync` and then sends `BookingCancelled` (no item left) or `BookingChanged` (remaining items) and records the matching event. The UI deletes resources through it.
- Why after the delete: emails go out only if the delete succeeded. A booking created between loading and deleting gets no email; the window is one request.

### D11 Cancel instead of delete
Cancelling sets `CancelledAt` and `CancelledById`; queries for conflicts, reminders and "My bookings" filter `CancelledAt IS NULL`.
- Why: the booking stays for questions about fees and for the event log; deletion only happens with the resource or the account.
- Deadline per resource: `Resource.CancellationDeadlineMinutes` (nullable int, 0–525600, default 1440 for new and migrated resources). For a booking: self-cancel allowed if every resource has a deadline and `now <= Start - max(deadlines)`.
- Why optional instead of a very large value: "users cannot cancel" is a state, not a long deadline; the UI can say so and hide the button.
- Who: user the booking is for (deadline); holders of `BookForOthers` for bookings of other users and administrators for all, until `End`. `BookingPolicy` (pure) decides `CanCancel`/`CanChange` for the UI and the service.

### D12 Change only by staff
`BookingService.ChangeAsync(actor, id, input)` is allowed if the actor holds `BookForOthers` (administrators implicitly) and `Booking.UserId != actor`. It runs `CheckAsync` with the actor as booking user, excludes the booking from conflicts, skips "start in the past" if the start is unchanged, replaces items, values and attributes and recomputes prices in one `BEGIN IMMEDIATE` transaction. `BookedById` stays; `ChangedAt`/`ChangedById` are set. The caller passes the `ChangedAt` of the version the form was opened with; if the stored value differs, the change is rejected with `ChangedMeanwhile` (optimistic concurrency without an extra column).
- Why: users cancel and rebook within the deadline; changing would let them move a booking past the deadline.

### D13 Change and cancel emails
Types `BookingChanged` and `BookingCancelled`, same placeholders as the confirmation plus `{ActedBy}` (paragraph only if acting user ≠ recipient). Rendered in `Booking.Culture`.

## Risks / Trade-offs

- [`BEGIN IMMEDIATE` serializes all booking writes] → Writes are short; fine for one lab.
- [Synchronous confirmation delays the response up to `Email:TimeoutSeconds`] → Same as account emails; the outbox can replace it later.
- [Reminder language follows the booking user, e.g. staff booking for a student] → Acceptable until users have a language preference.
- [Booking attributes apply to all resources (D5)] → Attributes that only concern some resources are optional or modelled as options.
- [Staff find bookings of others only through "made by me" or a link] → The change for viewing bookings adds the calendar.
- [A change by staff keeps `BookedById`] → `ChangedById` and the event log show who changed it.
- [Durations, prices and minimum durations use local wall-clock differences, so on daylight saving nights they are off by one hour and the repeated hour in autumn is ambiguous] → Acceptable for a lab that is closed at night; revisit if bookings span these hours.

## Migration Plan

Migration `AddBookings` adds `Resources.CancellationDeadlineMinutes` (existing rows 1440) and creates the four tables with indexes on `BookingItems(ResourceId)`, `Bookings(Start, End)` and `Bookings(UserId)`. No data migration.

## Open Questions

- Default lead time: 1440 minutes (one day) or shorter?
