## Context

`EventEdit.razor` holds `registrationEnabled` (switch), `access` (radio: all users, roles) and separate date and time pickers for start and end. The domain (`EventRegistrationInput`) keeps `RegistrationEnabled` and `RegistrationAccess`.

## Goals / Non-Goals

**Goals:** one control for registration; start and end move together.

**Non-Goals:** no change to the event model, services or saved data; no duration behavior in the blocked time form.

## Decisions

- **Registration choice**: a UI-only enum (`None`, `AllUsers`, `Roles`) mapped to `RegistrationEnabled` + `RegistrationAccess` when loading and saving. Alternative: add a `None` value to `EventRegistrationAccess` → changes the model and migration for a UI concern.
- **Duration**: a pure helper `EventDuration.MoveStart` and `MoveEnd` return the new start and end; the pickers bind through setters that call them. Unit-testable without the UI. The previous duration is taken from the values before the change; if the previous end is not after the start (invalid), the end is left as is. A running event (start before now) keeps its start, so a wrong end is reported at the end field.

## Risks / Trade-offs

- [Typing a date digit by digit in an editable picker triggers several changes] → the pickers commit on blur/enter, so only the final value moves the end.
