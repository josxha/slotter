# Blocked times

A blocked time makes resources unavailable for a period, for example while a machine is broken, in maintenance or used for an event. Blocked times are not bookings: they have no price or user, send no emails and do not count as usage. Path: **Blocked times** in the main navigation (`/blocked-times`). Requires the permission "Manage blocked times"; "Manage resources" is not enough.

## List

The list shows resources, period, blocked instances, reason and creator, newest start first. Select a column header to sort by that column, or search by resource, reason or creator. A running blocked time is marked **Running**. Filters:

- **Period**: "Current and upcoming" (default), "Past" or "All".
- **Resource** and **Group**.

## Create or edit a blocked time

1. Select **New blocked time**, a blocked time in the list, or **Copy** on a blocked time to start from its resources, period, instances and reason.
2. Select the resources. **All resources** selects every resource; **Add group** adds all resources of a group. Deselect single resources as needed.
3. Enter start date and time (default: now on create).
4. Switch off **Until further notice** and enter end date and time, or leave it on for an open end.
5. Switch off **All instances** to block only some instances of each resource (e.g. 1 of 2 printers). A number above the instances of a resource blocks all of them.
6. Enter a reason (at most 200 characters). Users see it on the booking page when the blocked time blocks all instances of a resource.
7. Save.

Blocked times of the same resource may overlap; their blocked instances add up. They are not bound to opening hours or slots.

## Affected bookings

If bookings that have not ended exceed the free instances during the new or changed period, saving shows them under **Affected bookings** with user, resources and time. Nothing is saved yet. Choose per booking:

- **Keep** (default): the booking stays valid. A later change that keeps its time and resources is allowed; moving it into the blocked time is rejected.
- **Cancel**: the booking is cancelled by you when you confirm, regardless of cancellation deadlines. The user receives the cancellation email with period and reason of the blocked time.

**Cancel all** selects cancel for every booking. **Confirm and save** saves the blocked time and the cancellations together. **Abort** saves nothing. If someone booked or cancelled in the meantime, nothing is saved and the list is shown again.

## End now and delete

**End now** (list and form) sets the end of a running blocked time to the current time; the resources are bookable again from then on. Delete removes a blocked time after confirmation. Ended blocked times stay until deleted.

Blocked times of [events](events.md) show "Event: name" as reason, link to the event for users with "Manage events" and have no actions; they change only through their event.

Deleting a resource removes it from its blocked times; a blocked time without resources is deleted. Deleting the creator's account keeps the blocked time ("deleted user").

## Event log

Creating, changing and deleting a blocked time is recorded with resources, period and reason; changes list old and new values.

## Rules

[blocked-times spec](https://github.com/josxha/slotter/blob/main/openspec/specs/blocked-times/spec.md), [blocked time management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/blocked-time-management-ui/spec.md).
