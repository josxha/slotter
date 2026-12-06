## Context

Events (`Slotter/Events`) own bookings for used resources and blocked times for blocked resources. They already carry `Places` and `Fee`, but there is no participant. `/events` and `/events/{id}` are management pages behind "Manage events". Bookings have reminders (`BookingReminderService`), attribute validation (`BookingAttributes`) and serialized saves (SQLite `BEGIN IMMEDIATE`).

## Goals / Non-Goals

**Goals:** sign-up by participants, organizer view of participants, emails, completion with role assignment, payment mark.

**Non-Goals:** waiting list, registering other users, refresher dates, online payment, multilingual question labels.

## Decisions

### D1 A registration is not a booking
A registration is its own entity `EventRegistration` and occupies no resource. The event's used resources already hold the machines and count as usage; per-participant bookings would duplicate occupation, need instances per participant and appear in booking lists and the calendar. Alternative rejected: one booking per participant on an "introduction" resource (legacy model); it needs a resource per event type and has no event link.

### D2 Data model
- `Event`: `RegistrationEnabled` (bool), `RegistrationAccess` (`AllUsers`, `Roles`), `CompletionRoleId` (nullable FK, set null on role delete).
- `EventRegistrationRole` (EventId, RoleId), composite key; FKs cascade from event, restrict from role.
- `EventQuestion` (Id, EventId, Position, Label, Type, Required, MaxLength, Choices as JSON string list, Url); cascade from event.
- `EventRegistration` (Id, EventId, UserId, RegisteredAt, Status, CancelledAt, CancelledById, CancellationReason, Fee, Language, SendReminder, ReminderSentAt, CompletedAt, CompletedById, PaidAt, PaidById); unique index (EventId, UserId). Re-registration reuses the row and resets answers, fee, language, reminder and marks.
- `EventRegistrationAnswer` (RegistrationId, Position, Label, Value); cascade from registration. Label and value are copies, as for booking attribute values.
- Migration `AddEventRegistration`.

### D3 Serialized registration
`EventRegistrationService.RegisterAsync` runs in one transaction (`BEGIN IMMEDIATE`, as `BookingService`): load event, check access, count active registrations, insert. The write lock makes the count and the insert atomic. The same lock covers `EventService.SaveAsync`, so place changes and registrations do not interleave.

### D4 Question validation shared with booking attributes
The type checks of `BookingAttributes` (required, max length, choice) move to a static helper `AttributeAnswers` used by booking attributes and event questions. Questions are entered in the event form, not configuration, so label languages are not supported.

### D5 Access rules in one pure class
`EventAccess` (no EF Core) decides `CanView`, `CanRegister` with a reason, `CanCancelOwn`, `CanMarkCompleted` from event state, the user's roles and permissions, registration state, active count and now. Pages and services use it; unit tests cover the matrix.

### D6 Completion role
Setting `CompletionRoleId` checks `RoleRules.CanPassOn` against the actor's permissions and rejects `Administrator`. Marking completed adds the role through `RoleService` membership code, so the role assignment event log entry and the security stamp refresh (`Changes take effect immediately`) apply. The check happens when the role is set, not on every completion: the organizer may later lack the permissions without breaking the event.

### D7 Reminders
`BookingReminderService` gets a second query for due registrations (`SendReminder`, `ReminderSentAt` null, event scheduled, registration active, start − lead ≤ now < start). It marks `ReminderSentAt` in the same transaction pattern as bookings. Moving an event resets `ReminderSentAt` of its registrations when the start changes.

### D8 Pages and URLs
- `/events` (`EventsPage.razor`): tab "Upcoming" for all signed-in users, tab "Manage" with the existing list for "Manage events".
- `/events/{id}` (`EventPage.razor`): details, register/cancel, participants and history for managers. Unknown or not viewable events → not found.
- `/events/{id}/edit` (`EventEdit.razor`): the existing form. `/events/new` unchanged. Email links to `/events/{id}` stay valid.
- The `Events` nav entry moves out of the permission check.

### D9 Emails
New `EmailTypes`: `EventRegistered` (participant), `EventRegistrationNotice` (responsible: registered or cancelled), `EventRegistrationCancelled` (participant: removed or event cancelled, with reason), `EventMoved` (participant), `EventReminder` (participant). Sent after commit through `IEmailService`; failures are recorded and ignored, as for other emails.

### D10 Role deletion
`RoleService.DeleteAsync` adds a check for events that have not ended and use the role for registration access or as completion role. For ended events the FK sets `CompletionRoleId` to null and the registration role rows are deleted in the same transaction.

### D11 Account deletion
An `IUserDeletionParticipant` deletes the user's registrations and sets actor columns (`CancelledById`, `CompletedById`, `PaidById`) to null.

## Risks / Trade-offs

- [Organizers can grant a role by marking completion] → limited to roles the organizer could pass on when setting the role; `Administrator` excluded; completion is logged.
- [Unique row per user and event drops the old cancellation when re-registering] → the event log keeps the cancellation.
- [`/events` becomes visible to all users] → events without registration are listed only for managers; restricted events only for holders of a selected role.

## Migration Plan

EF Core migration `AddEventRegistration` adds columns to `Events` (defaults: registration off, access all users) and the new tables. Existing events stay without registration.
