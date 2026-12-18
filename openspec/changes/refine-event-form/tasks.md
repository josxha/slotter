## 1. Registration choice

- [x] 1.1 One radio group with three options in `EventEdit.razor`, mapped to the existing model; resx keys (en, de); verified by updated binding for "Add a quiz question" and new bindings for "No registration hides the settings", "Restricted registration"
- [x] 1.2 Update the registration step in `docs/features/events.md`

## 2. Keep the duration

- [x] 2.1 `EventDuration.MoveStart`/`MoveEnd` with unit tests (move start, move start time, end before start, longer event, invalid previous period)
- [x] 2.2 Start and end pickers use it; verified by bindings for the four "Keep the duration" scenarios
- [x] 2.3 Mention in `docs/features/events.md` that the end moves with the start

## Workflow follow-up

- Human review, then `openspec archive refine-event-form` and spec links in `docs/` to `openspec/specs/`.
