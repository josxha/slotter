# Options

An option is a choice made when booking, e.g. "Material" with the values "PLA" and "rPLA". An option is defined once and can be used by any number of resources. Options are managed under **Resources → Options** with the permission "Manage resources".

## Name and display name

Each option has a unique name that only administration shows, e.g. "Material (no TPU)". An optional display name is what users see when booking, e.g. "Material"; without one they see the name. Several options can share a display name, so similar options can be told apart in administration but look the same when booking. A resource cannot use two options shown with the same name. [Statistics](statistics.md) count options shown with the same name together.

![Option values with prices, access and booking rules](../images/screenshots/option-values.png){ .screenshot }

## Values

By default a value changes nothing compared to the resource. Each value can override:

- **The price** per hour or per day, added to the resource price (negative for a discount) or replacing it.
- **Access**: only holders of selected roles instead of everyone who may book the resource.
- **Booking rules**: slot length, minimum duration and end of booking. Example: a sewing machine with the values "On site" (by the hour) and "Lending" (by the day, returned at a later opening).

The form shows one value at a time; the others show a one-line summary of what they override. A value can be duplicated to create a similar one, and values can be moved. Bookings offer the values in this order.

![Booking a sewing machine for lending by the day](../images/screenshots/book-by-day.png){ .screenshot }

Options are assigned in the [resource form](resources.md), where each can be marked as required. The form can also create a new option with just the names of its values.

An option used by a resource cannot be deleted; the message names the resources.

## Rules

[Resource options spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resource-options/spec.md), [prices and booking rules in the resources spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resources/spec.md).
