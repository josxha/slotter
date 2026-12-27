# Proposal

## Why

Resources in a group usually share booking access and opening hours, but both can only be set per resource. With many similar resources every resource has to be configured and kept in sync by hand. Booking fields already work on the group level; booking access and opening hours do not, and the `resource-groups` spec rules it out.

## What Changes

- A resource group can set booking access: no setting (default), all signed-in users, or selected roles.
- A resource in a group with access set inherits it (default for new resources), adds its own roles to the group's roles, or overrides it with its own access.
- A resource group can set opening hours: none (default), or a default schedule with role schedules.
- A resource in a group with opening hours inherits them (default for new resources) or overrides them with its own default schedule and role schedules. No merging. The end rule stays per resource.
- A group setting cannot be removed while resources inherit it; the rejection names the resources. Saving a resource that inherits a setting its group does not have is rejected.
- Schedules and roles used by a group cannot be deleted.
- Resource list shows effective access and default schedule and marks values that come from the group. The resource form offers the source per setting and shows the group's values when inherited. The group form gets booking access and opening hours.
- Existing resources keep their own settings (no behavior change after the update).
- Booking fields stay as they are.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resource-groups`: groups now affect booking access and opening hours; new requirements for group access, group opening hours and settings in use.
- `resources`: default schedule, role schedules and booking access are the effective values (own or from the group).
- `resource-management-ui`: resource list shows effective values with their source; new requirements for the source choice in the resource form and the settings in the group form.
- `opening-hours`: a schedule used by a group cannot be deleted.
- `access-control`: a role used by a group cannot be deleted.

## Impact

- Data model: group gets access and opening hours; resource gets a source per setting and an optional own default schedule. EF Core migration; existing resources migrated to "own".
- `BookingRules`, `ResourceRules`, `ResourceService`, `ResourceGroupService`, `BookingCalendarService`, `OpeningHoursService` and role deletion resolve effective settings.
- Pages: resource form, resource list, group form.
- Backup format (groups and resources carry new fields).
- Docs: resources feature page.
- Draft PR 190 (content translations) also changes the resource and group forms; whichever merges second resolves the conflicts.
