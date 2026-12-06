## Context

Events already open `/events/new?copy={id}` and fill the form from the loaded event. The other edit pages bind entity objects (resources, options) or form models (opening hours) directly.

## Decisions

- Same URL pattern for all entries: `/{list}/new?copy={id}`. An unknown id opens the empty form, like events.
- Copies are built by explicit methods (`Resource.CopyAsNew`, `ResourceOption.CopyAsNew`, `ScheduleForm.CopyOf`) that create new child rows without ids. A test compares the property list of the entities with the copied and excluded properties, so a new property is not dropped silently. Alternative: cloning by serialization; rejected, because ids and navigation properties would have to be reset by hand anyway.
- Names get a localized "(copy)" suffix, since schedule, resource, option and role names are unique; the user changes it before saving. `CopyName` cuts the original name so the result fits the maximum length. Events keep their name, because event names are not unique.
- Roles copy permissions only, and only those the user holds (`RoleRules.PassableSubset`); otherwise the form would show checked boxes the user cannot clear and the save would fail. Members would need the "manage members" right and are rarely the same.
- One `CopyButton` component renders the row action in all lists.

## Risks / Trade-offs

- A second copy of the same entry, or a copy of a copy, gets a name that is taken or ends in "(copy) (copy)". The save validation reports a taken name; the user renames. Finding the next free name would need the list of names in every form.
