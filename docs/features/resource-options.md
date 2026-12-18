# Options

An option is a choice made when booking, e.g. "Material" with the values "PLA" and "rPLA". Options are defined once and assigned to any number of resources. Path: **Administration → Options** (`/resource-options`). Requires the permission "Manage resources".

## Create or edit an option

1. Open **Options** and select **New option**, an existing option, or **Copy** on an option. A copy takes all values and the name with "(copy)"; nothing is saved before you save.
2. Enter a unique name and an optional description.
3. Add at least one value. Per value:

    | Field | Meaning |
    |---|---|
    | Value | Unique within the option. |
    | Price per hour | 2 decimals. Same on every resource. Values that add to the resource price may be negative (a discount); replacing values are 0 or more. A booking never costs less than 0 per hour, however large the discount. |
    | Price | **Added to resource price** or **Replaces resource price**. |
    | Access | Everyone with access to the resource, or holders of selected roles. |

4. Save. Removing a value deletes it.

Assign options to resources in the [resource form](resources.md); it can also create an option with value names only. Price per hour of a booking: resource price, replaced by a selected replacing value, plus all selected adding values, at least 0.

!!! note
    A resource may use only one option with replacing values. Saving an option is rejected if a replacing value would break this for a resource.

## Delete an option

Select the delete icon and confirm. An option used by a resource cannot be deleted; the error names the resources.

## Rules

[resource-options spec](https://github.com/josxha/slotter/blob/main/openspec/specs/resource-options/spec.md).
