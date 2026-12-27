# Proposal

## Why

Devices need maintenance, inspections and repairs, but Slotter has no place to record them. A resource with several instances (e.g. four printers of one model) cannot say which instance was serviced, because instances are only a number.

## What Changes

- Each instance of a resource with more than one instance gets a name, unique within the resource (e.g. "1", "2", "Left"). The resource form edits the names; new instances get the next free number. Existing resources get "1" to "n".
- Instance names identify instances in the maintenance log only. Bookings, blocks, events and the calendar keep counting instances.
- New permission "Maintain resources". Holders see the maintenance log of every resource and add, change and delete entries. "Manage resources" does not include it.
- Each resource has a maintenance log: entries with date, type (maintenance, inspection, repair, defect, note), optional instance, description, author, creation and change time; newest first.
- An overview lists every resource, and every instance of resources with several instances, with its last entry. Navigation entry "Maintenance" for holders.
- Creating, changing and deleting entries is recorded in the event log.
- Deleting a resource deletes its log; removing an instance keeps its entries with the instance name.
- Not included: maintenance intervals and reminders, blocking or marking resources out of order from the log, entries from defects reported at return, attachments.

## Capabilities

### New Capabilities
- `maintenance-log`: maintenance entries per resource and instance, permission "Maintain resources", event log, deletion rules.
- `maintenance-log-ui`: overview page, log page per resource, entry form, navigation entry, localization.

### Modified Capabilities
- `resources`: instance names in "Resource data"; deleting a resource deletes its maintenance log.
- `resource-management-ui`: instance names in the resource form; delete dialog names the number of maintenance entries.

## Impact

- Model: instance names per resource, maintenance entries; migration numbers existing instances.
- Authorization: new permission in the catalog and category "Resources".
- Backups: new sections; backup format version raised with upgrade.
- Account deletion: entries stay, author is removed.
- Docs: new feature page, resource page, privacy data inventory, README/feature lists.
