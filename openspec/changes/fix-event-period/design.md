# Design

## Context

`EventService.SaveAsync` accepts a new period on change, moves the event's bookings and blocks, reschedules reminders (`EventRegistrationService.RescheduleAsync`) and sends `EmailTypes.EventMoved` to participants and waiting users (`RegistrationEmailSender.SendMovedAsync`). The page `EventEdit.razor` serves new and stored events; it passes its date and time pickers, which keep the duration, to `EventFormFields` as the `Period` fragment.

## Goals / Non-Goals

**Goals:**
- The service rejects any changed start or end of a stored event, independent of the UI.
- Remove the code that only exists for moved events.

**Non-Goals:**
- A one-click "cancel and recreate" action. "Copy" already fills the new-event form.
- Changing existing history entries that recorded an interval change.

## Decisions

- **Reject in the service with its own problem code.** `SaveAsync` adds `EventProblemCode.PeriodFixed` at `EventFields.Start` when a stored event gets a different start or end. The UI never sends one, but direct callers (tests, future API) get the same rule. Alternative: ignore the submitted period silently; rejected because it hides errors.
- **Read-only pickers in the edit form.** `EventEdit.razor` sets `ReadOnly` on the four pickers of its `Period` fragment for a stored event. No hint is shown; the rejection message of the service names the way to a new date. `EventFormFields` stays unchanged, because the pickers already live in the page. Alternative: plain text instead of pickers; rejected because read-only pickers keep the layout of the new-event form.
- **Remove `EventMoved`.** Delete the email type, its resx keys, its placeholder group entry, `SendMovedAsync`, `RescheduleAsync` and the waiting-list notification. Stored custom templates of type `EventMoved` are deleted by a migration. A restored older backup may bring such rows back; they stay unused, because the template editor and the renderer only use known types.
- **History keeps rendering old interval entries.** The history panel stays able to show the field interval for entries recorded before this change; only new entries no longer contain it.
- **Start-in-the-past check only on creation.** With a fixed period the check for changes is unreachable and is removed.

## Risks / Trade-offs

- [Staff mistype a date and notice after saving] → They cancel and copy the event; registrations are not carried over, participants register again.
- [Conflict with open change `add-project-budgets` (PR 205), which also modifies "Event history"] → The change archived second rebases its MODIFIED block onto the archived text.

## Migration Plan

One EF Core migration deletes `EmailTemplate` rows of type `EventMoved`. Rollback: revert the migration; deleted custom texts are lost and fall back to the default text.
