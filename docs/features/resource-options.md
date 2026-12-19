# Options

An option is a choice made when booking, e.g. "Material" with the values "PLA" and "rPLA". Options are defined once and assigned to any number of resources. Path: **Resources → Options** (`/resource-options`). Requires the permission "Manage resources".

## Create or edit an option

1. Open **Options** and select **New option**, an existing option, or **Copy** on an option. A copy takes all values and the name with "(copy)"; nothing is saved before you save.
2. Enter a unique name and an optional description.
3. Add at least one value. Per value:

    | Field | Meaning |
    |---|---|
    | Value | Unique within the option. |
    | Price | 2 decimals, **per hour** or **per day**. Same on every resource. Values that add to the resource price may be negative (a discount); replacing values are 0 or more. |
    | Price mode | **Added to resource price** or **Replaces resource price**. |
    | Access | Everyone with access to the resource, or holders of selected roles. |
    | Slot length, Minimum duration, End of booking | Optional booking rules of the value; empty means as the resource. Example: "Lending" with slot length 1 day and "End in a later opening" for lending by the day. |

4. Save. Removing a value deletes it.

Assign options to resources in the [resource form](resources.md); it can also create an option with value names only. A booking has a price per hour and a price per day. The resource price, or the price of a selected replacing value, and the prices of all selected adding values each count towards their unit. Each of the two prices is at least 0: a discount only reduces prices of its own unit, so an hourly discount does not reduce a price per day. Rules: [prices per hour and per day](https://github.com/josxha/slotter/blob/main/openspec/specs/resources/spec.md).

!!! note
    A resource may use only one option with replacing values and only one option with booking rules. The slot length of a value must be a multiple of the slot length of each resource that uses the option. Saving is rejected if this would break.

## Delete an option

Select the delete icon and confirm. An option used by a resource cannot be deleted; the error names the resources.

## Rules

[resource-options spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resource-options/spec.md), [booking rules of option values](https://github.com/josxha/slotter/blob/main/openspec/changes/option-value-booking-rules/specs/resource-options/spec.md), [booking rules of the selected value](https://github.com/josxha/slotter/blob/main/openspec/changes/option-value-booking-rules/specs/resources/spec.md).
