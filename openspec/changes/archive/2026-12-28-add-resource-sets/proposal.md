# Proposal

## Why

Identical machines or seats are one resource with a number of instances today. They cannot be told apart, blocked on their own or get their own maintenance log (#126). Users still book "one of the set", never a specific member.

## What Changes

- **BREAKING** The number of instances of a resource is removed. A resource is a single resource, a set, or a member of a set.
- A set is booked like a resource today. Its instances are its members. Bookings are never assigned to a member.
- A member is a resource of its own with a name and description. It cannot be booked and has no booking settings, options, booking fields or booking access; these come from its set. It belongs to its set's group.
- A block of a member blocks one instance of its set. A member blocked by several blocks at once counts once.
- Each resource of a block has its own number of blocked instances. The block form offers, per set, all members, a number of members or selected members, and no choice for single resources.
- The calendar and the booking page show sets and single resources, never members. Blocked members appear on the set's rows like a block of one instance, without the member name. The booking page shows a note naming the blocked member.
- The resource form chooses the kind; a member form has only name, description and set. A set's form lists its members. In the resource list a set expands to show its members.
- **BREAKING** No data migration: existing resources with several instances become single resources. Migrations and backup formats may be reset (see design).
- Not in this change: resources outside a set that cannot be booked (#137), the maintenance log (#126), events that use a specific member.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resources`: resource data without instance count; sets and members; changing the kind; deleting a set.
- `blocks`: blocks of members count against their set.
- `booking-ui`: members are not offered; note for blocked members.
- `booking-calendar`: rows only for sets and single resources; blocked members without names.
- `resource-management-ui`: kind in the resource form and list; member list of a set.
- `block-management-ui`: members in the resource selection of the block form.

## Impact

- Model: `Resource` gets the kind and the set reference; `Resources.Instances` is no longer entered (see design).
- Services: `ResourceService`, `BookingService`, `BookingCalendarService`, `BlockedTimeService`, `EventService`, statistics resource lists.
- UI: resource form and list, block form, booking page, calendar.
- Backups, acceptance steps that arrange "with n instances", docs (resources, blocks, calendar pages), decision log.
- Supersedes the unmerged change `add-instance-names` (PR 217), which is closed.
