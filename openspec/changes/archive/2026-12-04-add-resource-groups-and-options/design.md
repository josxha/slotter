# Design

## Context

- Builds on the archived change `add-resource-management`: `Slotter/Bookables` with `Resource`, `ResourceMaterial`, `ResourceRole` (`Access`, `SelfBooking`), `ResourceRoleSchedule`, pure `ResourceRules`, `BookingRules`, `PriceCalculator`, and `ResourceService.CheckBookingAsync`.
- Permissions are read through `PermissionStore` on each booking check, without the 5 s cache.
- No bookings exist yet, so materials and option values have no references outside resources.

## Goals / Non-Goals

**Goals:**
- Reusable options with values, value prices and value access.
- Resource groups for ordering and filtering.
- Self-booking and access override as role permissions.

**Non-Goals:**
- Value prices per resource.
- Access, opening hours or options inherited from groups.
- Booking UI.

## Decisions

### D1 Terms
Code uses `ResourceOption` and `ResourceOptionValue`; `MaterialPriceMode` becomes `PriceMode`. The English UI says "Option" and "Value"; the German UI says "Variante" and "Ausprägung".
- Why: "option with values" is the usual term for a choice that changes the price (e.g. product options). "Extras" usually means add-ons without a choice.

### D2 Model
- `ResourceGroup`: Id, Name, NormalizedName (unique), Description.
- `Resource.GroupId`: nullable FK, restrict.
- `ResourceOption`: Id, Name, NormalizedName (unique), Description.
- `ResourceOptionValue`: Id, OptionId (cascade), Name, NormalizedName, PricePerHour (`decimal(9,2)`), PriceMode (`Adds`/`Replaces`), UsableByAll; unique (OptionId, NormalizedName).
- `ResourceOptionValueRole`: (ValueId cascade, RoleId restrict), key (ValueId, RoleId).
- `ResourceOptionAssignment`: (ResourceId cascade, OptionId restrict, Required), key (ResourceId, OptionId).
- Removed: `ResourceMaterial`, `Resource.MaterialRequired`, `Resource.SelfBookingEveryone`, `ResourceRoleKind.SelfBooking` rows. `ResourceRole` keeps only `Access`; the `Kind` column stays to keep the key stable.
- Removing a value deletes it; no bookings reference values yet. The booking change adds a reference check.

### D3 Permissions
`Permissions.BookResources` and `Permissions.BookWithoutAccess` in `All` with resx keys. They guard no page.
- Self-booking: booking user = target user, holds `BookResources`, and has access.
- Booking for others: holds `BookForOthers`; target needs access unless the booking user also holds `BookWithoutAccess`.
- `BookWithoutAccess` also skips value access checks for the target user.
- `Administrator` holds all permissions implicitly through `PermissionStore`.

### D4 Rules
`BookingRules.Check` takes the selected value ids instead of one material id and returns `BookingIssue` (violation plus option or value name). Violations: `OptionRequired(optionId)`, `OptionUnknown`, `OptionValueTwice(optionId)`, `OptionValueNoPermission(valueId)` replace `MaterialRequired` and `MaterialUnknown`. `PriceCalculator.PerHour(resource, values)`: base = replacing value's price if selected, else resource price; plus all adding values. `ResourceRules` rejects two assigned options that both contain a replacing value; `ResourceOptionRules` validates options and values.

### D5 Services
- `ResourceGroupService` and `ResourceOptionService` (scoped, `IDbContextFactory`): list, get, save, delete with "in use" check; FK restrict catches a reference added in between.
- `ResourceService.SaveAsync` and `ResourceOptionService.SaveAsync` run their checks (name, references, replacing options) and the save in one transaction.
- Renamed option values are saved in two steps inside that transaction (temporary normalized name `#<id>`, then the real one), so swapping two names does not hit the unique index.
- `RoleService.DeleteAsync` also checks `ResourceOptionValueRoles` and names "Option: Value".
- Saving an option re-checks the "one replacing option per resource" rule for all resources that use it.
- Events through `IEventRecorder` in category `Resources`: `GroupCreated/GroupChanged/GroupDeleted`, `OptionCreated/OptionChanged/OptionDeleted`.

### D6 Pages
`/resource-groups`, `/resource-groups/new`, `/resource-groups/{id}`, `/resource-options`, `/resource-options/new`, `/resource-options/{id}`, guarded by `ManageResources`, entries in `AdminNavGroup`. The resource list gets a group column and a group filter; the form gets a group select and an option list with a "required" checkbox instead of materials and self-booking.

## Risks / Trade-offs

- [After the update nobody can book themselves until roles get "book resources"] → documented in the operations update notes; acceptable before the first release.
- [Value prices are global; a machine with different material costs needs its own option] → accepted by the product owner.
- [Deleting a value later must respect bookings] → handled in the booking change.

## Migration Plan

One migration `AddResourceGroupsAndOptions`:
1. Create the new tables and `Resource.GroupId`.
2. If any material exists: create option "Material". Insert one value per distinct normalized material name; if the same name has different prices or modes, add a suffix `(<resource name> #<resource id>)`; names are truncated so the result fits 100 characters, the id keeps them unique. Assign "Material" to every resource with materials; `Required` = `MaterialRequired`.
3. Delete `ResourceRole` rows of kind `SelfBooking`; drop `ResourceMaterials`, `MaterialRequired`, `SelfBookingEveryone`.

Rollback: revert the migration; options and groups are lost, materials are not restored.
