## Why

Booking fields belong to one resource or one group. When several groups need the same field, such as "Paid by", administrators create a copy per group. The copies drift apart when choices change, and the statistics offer each copy as its own dimension, so "Paid by" appears once per group and cannot be filtered across groups.

## What Changes

- Booking fields are defined once in a central list at `/booking-fields` (label, type, choices or items, maximum length, link, phase, who gives feedback). Access with "Manage resources"; navigation entry "Booking fields".
- Groups and resources assign fields from that list, each at most once, ordered, with a "required" flag per assignment. A field can be assigned to any number of groups and resources.
- Changing a field in the list changes it for every group and resource that uses it. Stored answers keep their label and value (unchanged rule).
- Deleting a field is rejected while a group or resource uses it; the message names them.
- The resource and group forms assign fields instead of editing them, and offer "New booking field" to create a field in the list in the same save.
- A field assigned to both a resource and its group is asked once.
- Statistics offer each field once, however many groups and resources in the scope use it.
- **BREAKING** (data): existing fields are migrated. Fields with the same label, type, maximum length, choices, link, phase and feedback giver become one shared field; their "required" flags and positions become the assignments. Backup format version +1; older backups are upgraded on restore.

## Capabilities

### New Capabilities

### Modified Capabilities

- `booking-fields`: fields defined centrally and assigned to groups and resources; required per assignment; field pages; deletion rule; migration of existing fields.
- `resource-management-ui`: permission and navigation for `/booking-fields`; resource and group forms assign fields and create new ones.
- `usage-statistics`: one dimension per shared field across the scope; label collisions distinguished.

## Impact

- `BookingField` loses `ResourceId`, `ResourceGroupId`, `Position`, `Required`; new assignment entity per group or resource; EF Core migration with deduplication.
- `BookingFieldRules.For`, `BookingFieldSync`, `ResourceService`, `ResourceGroupService`, new `BookingFieldService`.
- New pages `BookingFieldList.razor`, `BookingFieldEdit.razor`; `FieldListEditor` reused for the field form; resource and group forms get an assignment list.
- `UsageStatisticsService` dimensions; `BackupCatalog` and `BackupFormat` (version 10 with upgrade step).
- Possible merge conflicts with open draft PR 202 (resource and group forms, statistics).
- Docs: `docs/features/booking-fields.md`, `resources.md`, `resource-groups.md`, `statistics.md`; decision log.
