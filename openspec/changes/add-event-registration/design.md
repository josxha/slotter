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
- `EventRegistrationRole` (EventId, RoleId), composite key; FKs cascade from event and role. Role deletion is blocked while an event that has not ended uses the role (D10).
- `EventQuestion` (Id, EventId, Position, Label, Type, Required, MaxLength, Choices as JSON string list, Url); cascade from event. Saving the event replaces all questions.
- `EventRegistration` (Id, EventId, UserId, RegisteredAt, ScheduledAt, Status, CancelledAt, CancelledById, CancellationReason, Fee, Culture, SendReminder, ReminderSentAt, CompletedAt, CompletedById, PaidAt, PaidById, Answers); unique index (EventId, UserId). Re-registration reuses the row and resets answers, fee, culture, reminder and marks.
- `Answers` is a JSON column of `EventAnswer(Label, Type, Value)`. Label and value are copies, so changed or removed questions do not change stored answers.
- Migration `AddEventRegistration`.

### D3 Serialized registration
`EventRegistrationService.RegisterAsync` runs in one transaction (`BEGIN IMMEDIATE`, as `BookingService`): load event, check access, count active registrations, insert. The write lock makes the count and the insert atomic. The same lock covers `EventService.SaveAsync`, so place changes and registrations do not interleave.

### D4 Question validation shared with booking attributes
`EventQuestions` maps each question to a `BookingAttributeDefinition` (key `q<position>`). `BookingAttributeRules.Check` and `Resolve` validate and normalize answers, and the booking form's attribute inputs (`AttributeInputs.razor`) render them. No new validation code. Questions are entered in the event form, not configuration, so label languages are not supported.

### D5 Access rules in one pure class
`EventRegistrationRules` (no EF Core) decides `HasAccess`, `CanView`, `RegisterProblem`, `CancelOwnProblem`, `RemoveProblem` and `CompleteProblem` from event state, the user's roles and permissions, registration state, active count and now. `EventRegistrationService` loads the state and applies the rules; unit tests cover the matrix.

### D6 Completion role
Setting `CompletionRoleId` checks `RoleRules.CanPassOn` against the actor's permissions and rejects `Administrator`. Marking completed adds the user role row in the same transaction and records `Roles.MemberAdded` with the actor. Permissions are read from the database per request, so the role takes effect immediately. The check runs twice: when the role is set (the organizer cannot pick a role they could not pass on) and on every completion that adds the role, against the role's current permissions, like `RoleService.AddMemberAsync`. Otherwise self-completion or later permission changes of the role would let any holder of "Manage events" grant permissions they lack. If the check fails, the completion mark is rejected; a mark without the role would hide that the participant did not get it.

### D7 Reminders
`BookingReminderService` gets a second query for due registrations (`SendReminder`, `ReminderSentAt` null, event scheduled, registration active, start − lead ≤ now < start, `ScheduledAt` before start − lead). It claims a registration with a conditional update, as for bookings. Moving the start sets `ScheduledAt` to now and clears `ReminderSentAt`.

### D8 Pages and URLs
- `/events` (`EventsPage.razor`): tab "Upcoming" for all signed-in users, tab "Manage" with the existing list for "Manage events".
- `/events/{id}` (`EventPage.razor`): details, register/cancel, participants and history for managers. Unknown or not viewable events → not found.
- `/events/{id}/edit` (`EventEdit.razor`): the existing form. `/events/new` unchanged. Email links to `/events/{id}` stay valid.
- The `Events` nav entry moves out of the permission check.

### D9 Emails
New `EmailTypes`: `EventRegistered` (participant), `EventRegistrationNotice` and `EventRegistrationCancelledNotice` (responsible user, not when they are the participant), `EventRegistrationRemoved` and `EventRegistrationEventCancelled` (participant, with reason), `EventMoved` (participant, with the old period), `EventReminder` (participant). Confirmation and reminder use the culture stored with the registration. Sent after commit by `RegistrationEmailSender` through `IEmailService`; failures are recorded and ignored, as for other emails.

### D10 Role deletion
`RoleService.DeleteAsync` adds events that have not ended and use the role for registration access or as completion role to the in-use list (issue `RoleUsedByResource`, message names resources, option values and upcoming events). For ended events the FKs set `CompletionRoleId` to null and delete the registration role rows.

### D11 Account deletion
Foreign keys handle it: registrations of the user cascade, actor columns (`CancelledById`, `CompletedById`, `PaidById`) are set to null. No `IUserDeletionParticipant` is needed.

## Risks / Trade-offs

- [Organizers can grant a role by marking completion] → limited to roles the organizer could pass on when setting the role; `Administrator` excluded; completion is logged.
- [Unique row per user and event drops the old cancellation when re-registering] → the event log keeps the cancellation.
- [`/events` becomes visible to all users] → events without registration are listed only for managers; restricted events only for holders of a selected role.

## Migration Plan

EF Core migration `AddEventRegistration` adds columns to `Events` (defaults: registration off, access all users) and the new tables. Existing events stay without registration.
