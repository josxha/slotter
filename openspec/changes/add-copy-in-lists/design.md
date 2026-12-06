## Context

Events already open `/events/new?copy={id}` and fill the form from the loaded event. The other edit pages bind entity objects (resources, options) or form models (opening hours) directly.

## Decisions

- Same URL pattern for all entries: `/{list}/new?copy={id}`. An unknown id opens the empty form, like events.
- Copies are built by explicit methods (`Resource.CopyAsNew`, `ResourceOption.CopyAsNew`, `ScheduleForm.CopyOf`) that create new child rows without ids. A test compares the property list of the entities with the copied and excluded properties, so a new property is not dropped silently. Alternative: cloning by serialization; rejected, because ids and navigation properties would have to be reset by hand anyway.
- Names get a localized "(copy)" suffix, since schedule, resource, option and role names are unique; the user changes it before saving. Events keep their name, because event names are not unique.
- Roles copy permissions only. Members would need the "manage members" right and are rarely the same.

## Risks / Trade-offs

- A suffixed name longer than the maximum fails validation at save; the form shows the usual error.
