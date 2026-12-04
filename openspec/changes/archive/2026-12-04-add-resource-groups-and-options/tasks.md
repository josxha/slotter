## 1. Domain and persistence

- [x] 1.1 Add `ResourceGroup`, `ResourceOption`, `ResourceOptionValue`, `ResourceOptionValueRole`, `ResourceOptionAssignment`, `Resource.GroupId`; remove materials and self-booking fields (verified by `dotnet build`)
- [x] 1.2 Migration `AddResourceGroupsAndOptions` with the data steps from design.md (verified by `DatabaseMigrationTests`: materials become values of "Material", name collision gets the resource suffix, `MaterialRequired` becomes `Required`)
- [x] 1.3 `ResourceGroupRules` and `ResourceOptionRules` validation (verified by `CatalogRulesTests`: name length, uniqueness, at least one value, duplicate value, negative price, restricted without role)
- [x] 1.4 `ResourceRules`: option assigned twice, two replacing options (verified by `ResourceRulesTests`)

## 2. Booking rules

- [x] 2.1 Permissions `BookResources`, `BookWithoutAccess` with resx keys (verified by `PermissionTests` catalog test)
- [x] 2.2 `BookingRules.Check`: self-booking by permission, book without access, option required, unknown option, two values, value access (verified by `BookingRulesTests`, one test per scenario in specs/resources and specs/resource-options)
- [x] 2.3 `PriceCalculator.PerHour` with several values (verified by `ResourceRulesTests.Price_per_hour_with_option_values`: no value, adds, replaces plus adds)
- [x] 2.4 `ResourceService.CheckBookingAsync` passes value ids and the new permissions (verified by `ResourceServiceTests`)

## 3. Services

- [x] 3.1 `ResourceGroupService` with in-use check and events (verified by `CatalogServiceTests`: group tests)
- [x] 3.2 `ResourceOptionService` with in-use check, replacing-option re-check and events (verified by `CatalogServiceTests`: option tests, including swapping value names)
- [x] 3.3 `RoleService.DeleteAsync` rejects roles used by option values (verified by `ResourceServiceTests.Role_used_by_resource_cannot_be_deleted`, value "Material: Resin")
- [x] 3.4 `ResourceService` saves group and option assignments, delete keeps options (verified by `ResourceServiceTests`)

## 4. UI

- [x] 4.1 Group pages and nav entry (verified manually with Playwright: list with counts, create, delete in use)
- [x] 4.2 Option pages with value editor and role selection (verified manually with Playwright, en and de)
- [x] 4.3 Resource list group column and filter; form with group and options, materials and self-booking removed (verified manually with Playwright)
- [x] 4.4 resx en/de for all new strings and events (verified by build and manual check in en and de)

## 5. Docs

- [x] 5.1 Update `docs/user-guide/resources.md`; add `docs/user-guide/resource-groups.md` and `docs/user-guide/resource-options.md` with nav and permission table rows (verified by `zensical build --strict`)
- [x] 5.2 Update notes in `docs/operations/` for the breaking change: assign "book resources" after the update (verified by `zensical build --strict`)
- [x] 5.3 Decision log entry: reusable options, self-booking as permission (verified by review)
- [x] 5.4 README feature list (verified by review)
