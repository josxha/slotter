# Blocks

A block makes resources unavailable for a period, for example while a machine is broken, in maintenance or used for an event. Blocks are not bookings: they have no price or user, send no emails and do not count as usage. Path: **Blocks** in the main navigation (`/blocks`). Requires the permission "Manage blocks"; "Manage resources" is not enough.

## List

The list shows resources, period, blocked instances, reason and creator, newest start first. Select a column header to sort by that column, or search by resource, reason or creator. A running block is marked **Running**. Filters:

- **Period**: "Current and upcoming" (default), "Past" or "All".
- **Resource** and **Group**.

## Create or edit a block

1. Select **New block**, a block in the list, or **Copy** on a block to start from its resources, period, instances and reason.
2. Select the resources. **All resources** selects every resource; **Add group** adds all resources of a group. Deselect single resources as needed.
3. Enter start date and time (default: now on create).
4. Switch off **Until further notice** and enter end date and time, or leave it on for an open end.
5. Switch off **All instances** to block only some instances of each resource (e.g. 1 of 2 printers). A number above the instances of a resource blocks all of them.
6. Enter a reason (at most 200 characters). Users see it on the booking page when the block blocks all instances of a resource.
7. Save.

Blocks of the same resource may overlap; their blocked instances add up. They are not bound to opening hours or slots.

## Conflicting bookings

Saving never asks about bookings. Bookings that have not ended and exceed the free instances during the block are kept, and the message after saving names their number. The block's page then lists them under **Conflicting bookings** with user, resource and time; the list stays as long as bookings conflict with the block, also when you open the block later.

- A conflicting booking stays valid. A later change that keeps its time and resources is allowed; moving it into the block is rejected.
- **Cancel booking** cancels it after confirmation, regardless of cancellation deadlines. The user receives the cancellation email with period and reason of the block.

A booking disappears from the list when it is cancelled or no longer conflicts, for example after the block was shortened. A booking under two blocks is listed on both.

## End now and delete

**End now** (list and form) sets the end of a running block to the current time; the resources are bookable again from then on. Delete removes a block after confirmation. Ended blocks stay until deleted.

Blocks of [events](events.md) show "Event: name" as reason, link to the event for users with "Manage events" and have no actions; they change only through their event.

Deleting a resource removes it from its blocks; a block without resources is deleted. Deleting the creator's account keeps the block ("deleted user").

## Event log

Creating, changing and deleting a block is recorded with resources, period and reason; changes list old and new values.

## Rules

[blocks spec](https://github.com/josxha/slotter/blob/main/openspec/changes/save-blocks-without-conflict-choice/specs/blocks/spec.md), [block management UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/save-blocks-without-conflict-choice/specs/block-management-ui/spec.md).
