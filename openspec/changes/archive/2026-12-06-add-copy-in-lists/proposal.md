## Why

Administrators often create entries that differ from an existing one in a few values: a second laser cutter, an opening hours schedule for another semester, the same maintenance block next week. Today they retype every field. Events already offer "copy".

## What Changes

- The lists of opening hours schedules, resources, resource options, blocked times and roles offer "copy" per row.
- "Copy" opens the "new" form filled with the values of that entry. Names get the suffix "(copy)", because names must be unique. Nothing is saved until the user saves the form.
- Roles copy the permissions the user holds, not their members. Built-in roles and blocked times of events offer no copy.
- The label "Copy" is shared with events.

## Capabilities

### Modified Capabilities

- `opening-hours-management-ui`: copy a schedule.
- `resource-management-ui`: copy a resource.
- `resource-options`: copy an option.
- `blocked-time-management-ui`: copy a blocked time.
- `role-management-ui`: copy a role.

## Impact

- List and edit pages of these entries (query parameter `copy`), `Resource.CopyAsNew`, `ResourceOption.CopyAsNew`, `ScheduleForm.CopyOf`, `CopyName`, `RoleRules.PassableSubset`, shared `CopyButton`. Resource string `Event_Copy` becomes `Common_Copy`; new `Common_CopyName`.
- Docs: `docs/features/opening-hours.md`, `resources.md`, `resource-options.md`, `blocked-times.md`, `roles.md`.
