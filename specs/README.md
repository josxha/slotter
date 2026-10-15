# Specs

Spec-driven development: every feature lives in its own folder and moves through five phases in order.

```
specs -> design -> tasks -> implementation -> evaluation
```

| Phase | File | Output | Gate |
|---|---|---|---|
| 1. Spec | `spec.md` | What and why, acceptance criteria | Approved by a human |
| 2. Design | `design.md` | How: components, data, flows | Approved by a human |
| 3. Tasks | `tasks.md` | Small, ordered, checkable steps | Approved by a human |
| 4. Implementation | code + ticked `tasks.md` | Working code, build passes | All tasks ticked |
| 5. Evaluation | `evaluation.md` | Pass/fail per acceptance criterion | All criteria pass |

## Rules
- Folder name: `NNN-feature-name` (e.g. `001-slot-booking`). Start from `_template/`.
- Do not start a phase before the previous one is approved.
- If implementation reveals the design is wrong, update `design.md` (and `spec.md` if scope changes) before continuing.
- Technical decisions made along the way go into `docs/decisions.md`.
- Keep the `Status` line in `spec.md` current: `Draft | Approved | In progress | Done`.
