# Tasks

## 1. Permission model and check

- [x] 1.1 Extend `Permissions` with `ManageRoles` and a catalog entry per permission (name, resx keys); verify by unit test that `All` contains both permissions and every entry has en and de strings
- [x] 1.2 Add `PermissionRequirement`, `PermissionHandler` and scoped `PermissionCache` (5 s); register policies with the requirement instead of `RequireRole`; verify with database tests: union of roles, no roles, `Administrator` holds all, change visible after cache expiry
- [x] 1.3 Add pure `RoleRules` (name trim, length 1–64, built-in protection, permission filtering); verify with unit tests

## 2. Role service

- [x] 2.1 Implement `RoleService` (list with member count and permissions, get, create, update, delete, search users, add member, remove member) with result codes; verify with SQLite in-memory tests for every scenario in `specs/access-control`
- [x] 2.2 Implement last-administrator check in a transaction; verify by test that removing the only member is rejected and removing one of two succeeds
- [x] 2.3 Log every change with acting user, role and target; verify by test with a captured logger

## 3. First account becomes administrator

- [x] 3.1 Add migration `SeedAdministratorRole` (insert role if missing); verify by test that a migrated empty database contains `Administrator`
- [x] 3.2 Add `SlotterUserManager` overriding `CreateAsync` and register it; verify by tests: first account holds `Administrator`, second holds no role, new account in an installation without administrators holds no role
- [x] 3.3 Remove `AdministratorSeeder`, `AuthorizationSettings`, the `Authorization` configuration section and `AdministratorSeederTests`; verify build and that no reference remains (`grep -r Administrators Slotter`)

## 4. UI

- [x] 4.1 Add `/roles` list page with delete confirmation; verify in browser with en and de
- [x] 4.2 Add `/roles/new` and `/roles/{id}` form (name, permissions, read-only for `Administrator`); verify validation errors and success messages in browser
- [x] 4.3 Add members section with user search, add and confirmed remove; verify in browser including the last-administrator message
- [x] 4.4 Add nav entry guarded by `ManageRoles`; verify a user with only "manage opening hours" sees no roles entry
- [x] 4.5 Add all strings to `AppStrings.resx` and `AppStrings.de.resx`; verify by the existing resource test or a new one that both files have the same keys

## 5. Documentation and checks

- [x] 5.1 Append decision "Role-based access control" to `docs/development/decisions.md`, superseding 012; mark 012 as superseded
- [x] 5.2 Update `AGENTS.md` access control rule if wording changes
- [x] 5.3 Run `dotnet build` and `dotnet test`; verify no new warnings and all tests pass
- [x] 5.4 End-to-end check with Playwright: grant role, user sees page without sign-in; remove permission, user gets access denied

## 6. Review fixes (PR #5)

- [x] 6.1 Serialize first-account and last-administrator checks in transactions; verify by concurrency tests on a file database
- [x] 6.2 Restrict `Administrator` membership changes to administrators; verify by tests for role manager and administrator
- [x] 6.3 Require `ManageRoles` for read methods; verify by test
- [x] 6.4 Unicode-aware `lower()` for SQLite; verify by search tests with umlauts

## 7. Navigation (review Joscha)

- [x] 7.1 Group management entries under "Administration" (`AdminNavGroup`), filtered per permission; verify in browser: administrator sees both entries, user with "manage opening hours" only that one, user without roles no group

## Workflow follow-up

- Archive `add-opening-hours-management` before archiving this change (the MODIFIED delta needs its main spec).
