# Tasks

## 1. Domain and data model

- [x] 1.1 Add entities `Resource`, `ResourceMaterial`, `ResourceRole`, `ResourceRoleSchedule` and their EF configuration (D2); add migration `AddResources`; verify a migration test applies it on SQLite in-memory
- [x] 1.2 Implement `ResourceRules` validation (name, description, price, instances, slot length, minimum duration, default schedule, access roles, self-booking roles, role schedules, materials, material required); verify unit tests for each scenario of "Resource data", "Slot length and minimum duration", "Default schedule", "Booking access" (validation), "Role schedules" (duplicate), "Materials"
- [x] 1.3 Implement access, booking for others, applicable schedules, end rules and `BookingRules.Check` (D3); verify unit tests for "Booking access", "Self-booking", "Booking for others", "Role schedules", "Booking end relative to opening hours", "Any applicable schedule suffices", "Booking rule check"
- [x] 1.4 Implement `PriceCalculator.PerHour`; verify unit tests for "Price per hour of a booking"

## 2. Services

- [x] 2.1 Implement `ResourceService` (list, get, save, delete, `CheckBookingAsync`, events via `IEventRecorder` per D4a); verify database tests for save, duplicate name, delete, and `CheckBookingAsync` for a role holder, a non-holder, booking for others, and immediate effect after adding a role member
- [x] 2.2 Extend `OpeningHoursService.DeleteAsync` and `RoleService.DeleteAsync` with the resource usage check (D5); verify tests "Delete schedule used by a resource rejected", "Role used by a resource" and existing tests
- [x] 2.3 Add `ManageResources` and `BookForOthers` to `Permissions` with resx keys (en, de); register services in `Program.cs`; verify the permission catalog test lists both and the role form shows "book for others"

## 3. UI

- [x] 3.1 Resource pages: list, form with all fields, access (all/roles), self-booking (everyone/roles), role schedules editor, materials editor, end rule, confirm delete; verify field errors for invalid slot length and duplicate name in a manual run
- [x] 3.2 Show resource names when deleting a schedule or role fails (`ScheduleUsedByResource`, `RoleUsedByResource`); verify manual run
- [x] 3.3 Add "Resources" to `AdminNavGroup` (D6); all strings in `AppStrings.resx` and `AppStrings.de.resx`; verify navigation per permission and German labels with a Playwright run (screenshots)

## 4. Documentation and checks

- [x] 4.1 Add decision 017 "Resources and role-based booking access" to `docs/development/decisions.md`; update `docs/development/architecture.md` building blocks; verify both files mention resources
- [x] 4.2 Run `dotnet build` without new warnings and `dotnet test` green; `openspec validate add-resource-management --strict` passes

## Workflow follow-up

- Archive only on explicit request; archive `add-opening-hours-management` and `add-role-management` first (MODIFIED deltas).
