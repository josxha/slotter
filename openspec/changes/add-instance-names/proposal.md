# Proposal

## Why

A resource with several instances (e.g. four printers of one model) cannot say which instance is meant, because instances are only a number. A block for one broken printer only says "1 of 4", so users do not know which device not to use. Maintenance records per device need the same identity later.

## What Changes

- Each instance of a resource with more than one instance gets a name, unique within the resource (e.g. "1", "2", "Left"). The resource form edits the names; new instances get the next free number. Existing resources get "1" to "n".
- Bookings stay counted on the resource: users use any free instance and are never assigned to one.
- A block blocks all instances, a number of instances, or selected named instances.
- The block list, the block form, copying a block and the booking page show the names of selected instances.
- The calendar shows no instance names, so users do not think a row is a specific device; a block of selected instances looks like a block of that number.
- An instance named by a block that has not ended cannot be removed. Ended blocks keep the name the instance had.
- Not included: naming instances in event blocks (events keep "all" or a number), maintenance log (follows as its own change).

## Capabilities

### New Capabilities

### Modified Capabilities
- `resources`: instance names, names for existing resources.
- `resource-management-ui`: instance names in the resource form.
- `blocks`: blocks of selected instances, overlap counting, removing blocked instances.
- `block-management-ui`: selected instances in form, list, search and copy.
- `booking-calendar`: rows and entries never show instance names.
- `booking-ui`: blocks of selected instances are shown with instance names as a hint.

## Impact

- Model: instance rows per resource; blocks reference selected instances; migration names existing instances.
- Booking conflict check: blocked instances counted from numbers and selected instances.
- Backups: new sections, format version raised with upgrade.
- Docs: resource and block feature pages.
