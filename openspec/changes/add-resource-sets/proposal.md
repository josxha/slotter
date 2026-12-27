# Proposal

## Why

Identical machines are one resource with a number of instances today. Single machines of such a set cannot be told apart, blocked on their own or get their own maintenance log (#126). Users still book "a printer of the set", never a specific machine.

## What Changes

- **BREAKING** The number of instances of a resource is removed. A resource is a single resource, a set, or a device of a set.
- A set is booked like a resource today. Its instances are its devices. Bookings are never assigned to a device.
- A device is a resource of its own with a name and description. It cannot be booked and has no booking settings, options, booking fields or booking access; these come from its set. It belongs to its set's group.
- A block of a device blocks one instance of its set. A device blocked by several blocks at once counts once.
- The calendar and the booking page show sets and single resources, never devices. Blocked devices appear on the set's rows like a block of one instance, without the device name. The booking page shows a note naming the blocked device.
- The resource form chooses the kind; a device form has only name, description and set. A set's form lists its devices.
- **BREAKING** No data migration: existing resources with several instances become single resources. Migrations and backup formats may be reset (see design).
- Not in this change: resources outside a set that cannot be booked (#137), the maintenance log (#126), events that use a specific device.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resources`: resource data without instance count; sets and devices; changing the kind; deleting a set.
- `blocks`: blocks of devices count against their set.
- `booking-ui`: devices are not offered; note for blocked devices.
- `booking-calendar`: rows only for sets and single resources; blocked devices without names.
- `resource-management-ui`: kind in the resource form and list; device list of a set.
- `block-management-ui`: devices in the resource selection of the block form.

## Impact

- Model: `Resource` gets the kind and the set reference; `Resources.Instances` is no longer entered (see design).
- Services: `ResourceService`, `BookingService`, `BookingCalendarService`, `BlockedTimeService`, `EventService`, statistics resource lists.
- UI: resource form and list, block form, booking page, calendar.
- Backups, acceptance steps that arrange "with n instances", docs (resources, blocks, calendar pages), decision log.
- Supersedes the unmerged change `add-instance-names` (PR 217), which is closed.
