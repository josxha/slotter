# Proposal

## Why

Materials are defined per resource, so the same material on several 3D printers is entered and priced several times and cannot be restricted to roles. Self-booking is set per resource although operators decide it per role. A long resource list has no grouping.

## What Changes

- **Resource groups** (e.g. "3D printing", "Laser cutting") to order and filter resources. A resource belongs to at most one group. Groups carry no permissions and no settings that resources inherit.
- **Options** replace materials: an option (e.g. "Material") has a description and values (e.g. "PLA", "rPLA"). Each value has a price per hour, a price mode (adds to or replaces the resource price) and an access setting: all users or holders of selected roles. Options are defined once and assigned to any number of resources; per assignment the option can be required. **BREAKING**: per-resource materials are migrated to options.
- **Self-booking** becomes the permission "book resources" on roles. The per-resource self-booking setting is removed. **BREAKING**: roles must be given the permission after the update.
- **Book without access**: new permission. Together with "book for others" it allows booking a resource or an option value for a user who has no access to it.
- "Book for others" and booking access per resource (all or selected roles) stay as they are.
- Deleting a role is also rejected while an option value uses it. Deleting an option is rejected while a resource uses it. Deleting a group is rejected while a resource belongs to it.
- Out of scope: prices per resource for an option value, groups that grant access, nested groups.

## Capabilities

### New Capabilities
- `resource-groups`: Groups of resources, assignment, filter, management pages.
- `resource-options`: Options and values with price and access, assignment to resources, management pages.

### Modified Capabilities
- `resources`: Self-booking becomes a permission; new "book without access"; materials removed; price and booking rule check use option values; deletion removes option assignments.
- `access-control`: "Delete a role" is also rejected while an option value uses the role.
- `role-management-ui`: Rejected role deletion names option values too.
- `resource-management-ui`: Pages for groups and options, group column and filter in the resource list, form with group and options instead of materials and self-booking.

## Impact

- `Slotter/Bookables`: new entities, `BookingRules`, `PriceCalculator`, `ResourceService`; new services for groups and options.
- Migration: new tables, materials to options, self-booking columns removed.
- `Permissions`: `BookResources`, `BookWithoutAccess`; `RoleService` usage check.
- Pages under `Components/Pages/Bookables`, `AdminNavGroup`, resx en/de.
- Docs: `docs/user-guide/resources.md`, new user guide pages for groups and options, operations note on the update, decision log.
