# Options

An option is a choice made when booking, e.g. "Material" with the values "PLA" and "rPLA". An option is defined once and can be used by any number of resources. Options are managed under **Resources → Options** with the permission "Manage resources".

![Option values with prices, access and booking rules](https://raw.githubusercontent.com/josxha/slotter/0c7863a5392d31f46da060925f2fb7471e9b5d7b/148/option-form.png){ .screenshot }

## Values

Each value of an option can have:

- **A price** per hour or per day that is added to the resource price (negative for a discount) or replaces it.
- **Access**: everyone who may book the resource, or only holders of selected roles.
- **Booking rules** that differ from the resource: slot length, minimum duration and end of booking. Example: a sewing machine with the values "On site" (by the hour) and "Lending" (by the day, returned at a later opening).

![Booking a sewing machine for lending by the day](https://raw.githubusercontent.com/josxha/slotter/0c7863a5392d31f46da060925f2fb7471e9b5d7b/148/booking-lending.png){ .screenshot }

Options are assigned in the [resource form](resources.md), where each can be marked as required. The form can also create a new option with just the names of its values.

An option used by a resource cannot be deleted; the message names the resources.

## Rules

[Resource options spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resource-options/spec.md), [prices and booking rules in the resources spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resources/spec.md).
