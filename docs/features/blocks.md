# Blocks

A block makes resources unavailable for a period, for example while a machine is broken or in maintenance. Blocks are not bookings: they have no user or price and send no emails. They are managed under **Blocks** with the permission "Manage blocks".

## Create a block

1. Select **New block**, or **Copy** on an existing block.
2. Select the resources: single resources, whole groups or all resources.
3. Block all instances, a number of them (e.g. 1 of 2 printers), or selected instances by name (e.g. the printer "Left"). Users see blocks of selected instances on the booking page as a note; the calendar shows them like a block of the same number of instances.
4. Enter the start and either an end or **Until further notice**.
5. Enter a reason. Users see it when booking, e.g. "Maintenance".
6. Save.

Saving never asks about bookings. Upcoming bookings that no longer fit stay valid, and the block's page lists them as **Conflicting bookings** as long as they conflict. Cancel a booking there if needed; its user gets an email with the reason.

## List

The list shows current and upcoming blocks by default, with filters for past blocks, resources and groups. A running block can be ended immediately with **End now**, which makes the resources bookable again.

Blocks created by an [event](events.md) show the event's name and change only through the event.

## Rules

[Blocks spec](https://github.com/josxha/slotter/blob/main/openspec/specs/blocks/spec.md), [block management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/block-management-ui/spec.md).
