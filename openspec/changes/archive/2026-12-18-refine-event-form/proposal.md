## Why

In the event form, who may register is set with two controls (a switch and, when on, two options), and moving the start leaves the end at its old value, so the event ends before it starts until the organizer fixes the end by hand (#72, #76).

## What Changes

- Registration is one choice with three options: "No registration required", "All signed-in users can register", "Only holders of selected roles can register" (shows the role selection). Completion role and questions are shown for the second and third option (#76).
- Changing the start date or time moves the end by the same amount. Changing the end to a point before the start moves the start so the previous duration is kept; an end after the start changes only the duration (#72).

Out of scope: the same duration behavior in the blocked time form.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `event-registration-ui`: "Registration settings in the event form" uses one choice with three options.
- `event-management-ui`: new requirement "Keep the duration".

## Impact

- `EventEdit.razor`, resx keys for the three options (en, de).
- Step binding for "Add a quiz question"; new acceptance scenarios.
- `docs/features/events.md` (step for registration settings).
