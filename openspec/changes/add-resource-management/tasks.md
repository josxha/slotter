# Tasks

## 1. Domain and data model

- [ ] 1.1 Add entities `Resource`, `ResourceMaterial`, `ResourceAccessGroup`, `ResourceGroupSchedule`, `UserGroup`, `UserGroupMember` and their EF configuration (D1, D2); add migration `AddResourcesAndGroups`; verify `dotnet ef migrations` builds and a migration test applies it on SQLite in-memory
- [ ] 1.2 Implement `ResourceRules` validation (name, description, price, instances, slot length, minimum duration, default schedule, access, group schedules, materials, material required); verify unit tests for each scenario of "Resource data", "Slot length and minimum duration", "Default schedule", "Booking access", "Materials"
- [ ] 1.3 Implement applicable schedules, end rules and `BookingRules.Check` (D3); verify unit tests for "Group schedules", "Booking end relative to opening hours", "Any applicable schedule suffices", "Booking rule check"
- [ ] 1.4 Implement `PriceCalculator.PerHour`; verify unit tests for "Price per hour of a booking"

## 2. Services

- [ ] 2.1 Extract the user search of `RoleService` into a shared helper; verify existing role search tests stay green
- [ ] 2.2 Implement `GroupService` (list, get, save with unique name, delete only unused, search/add/remove members, logging); verify database tests for "Groups", "Group membership", "Delete only unused groups", "Deleting a user removes memberships", "Log group changes"
- [ ] 2.3 Implement `ResourceService` (list, get, save, delete, `CheckBookingAsync`, logging); verify database tests for save/duplicate/delete and a `CheckBookingAsync` test with a group member and a non-member
- [ ] 2.4 Extend `OpeningHoursService.DeleteAsync` with the resource usage check (D5); verify test "Delete schedule used by a resource rejected" and existing opening hours tests
- [ ] 2.5 Add `ManageResources` and `ManageGroups` to `Permissions` with resx keys (en, de); register services in `Program.cs`; verify permission catalog test lists both

## 3. UI

- [ ] 3.1 Group pages: list, form with name/description, member list, user search, confirm dialogs for member removal and group deletion, in-use error; verify bUnit or service-level tests where present and a manual run
- [ ] 3.2 Resource pages: list, form with all fields, access (all/groups), group schedules editor, materials editor, end rule, confirm delete; verify field errors for invalid slot length and duplicate name in a manual run
- [ ] 3.3 Opening hours delete: show resource names for `ScheduleUsedByResource`; verify manual run
- [ ] 3.4 Add "Resources" and "Groups" to `AdminNavGroup` (D6); all strings in `AppStrings.resx` and `AppStrings.de.resx`; verify navigation per permission and German labels with a Playwright run (screenshots)

## 4. Documentation and checks

- [ ] 4.1 Add decision 015 "Resources, groups and booking access" to `docs/decisions.md`; update `docs/architecture.md` building blocks; verify both files mention resources and groups
- [ ] 4.2 Run `dotnet build` without new warnings and `dotnet test` green; `openspec validate add-resource-management --strict` passes

## Workflow follow-up

- Archive only on explicit request; archive `add-opening-hours-management` first (MODIFIED delta on `opening-hours`).
