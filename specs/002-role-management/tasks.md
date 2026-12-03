# Tasks: Manage Roles

**Input**: Design documents from `/specs/002-role-management/`

**Tests**: Required by constitution III; one test per acceptance scenario where automatable.

Format: `[ID] [P?] [Story] Description`

## Phase 1: Foundational

- [x] T001 `ApplicationRole` (Description, IsSystem) in `Slotter/Data/ApplicationRole.cs`; context switched to `IdentityDbContext<ApplicationUser, ApplicationRole, string>`, seed "Administrator" (id `administrator`) in `Slotter/Data/ApplicationDbContext.cs`
- [x] T002 Migration `AddRoleManagement` in `Slotter/Data/Migrations/`
- [x] T003 [P] Permission catalog in `Slotter/Authorization/Permissions.cs`; names and descriptions in `Slotter/Resources/AppStrings.resx` and `.de.resx`
- [x] T004 `PermissionRequirement` + `PermissionHandler` (DB lookup, Administrator = all) in `Slotter/Authorization/PermissionHandler.cs`; one policy per permission in `Slotter/Authorization/Policies.cs`; remove `AdministratorHandler`, `AuthorizationSettings`, `Authorization` section in `Slotter/appsettings.json`
- [x] T005 Switch `Slotter.Tests/OpeningHoursServiceTests.cs` from configured administrators to role membership

## Phase 2: User Story 1 - Define roles with permissions (P1)

- [x] T006 [US1] Tests: create, edit permissions, duplicate name (case-insensitive), empty permissions, concurrent edit, system role protected in `Slotter.Tests/RoleServiceTests.cs`
- [x] T007 [US1] `RoleInput` and `RoleService` (List, Save, authorization) in `Slotter/Roles/`
- [x] T008 [US1] Roles page and `RoleDialog` in `Slotter/Components/Pages/Roles/`

## Phase 3: User Story 2 - Assign roles to users (P1)

- [x] T009 [US2] Tests: assign, union, effect without new sign-in, search (partial, umlaut, first+last name), duplicate assignment in `Slotter.Tests/RoleServiceTests.cs` and `Slotter.Tests/PermissionHandlerTests.cs`
- [x] T010 [US2] `SearchUsersAsync`, `AddToRoleAsync`, `RemoveFromRoleAsync` in `Slotter/Roles/RoleService.cs`
- [x] T011 [US2] Users page with search and confirmation on removal in `Slotter/Components/Pages/Roles/Users.razor`

## Phase 4: User Story 3 - Enforce permissions (P1)

- [x] T012 [US3] Tests: denied commands without permission (roles, opening hours) in `Slotter.Tests/RoleServiceTests.cs`
- [x] T013 [US3] Navigation entries by policy in `Slotter/Components/Layout/NavMenu.razor`; pages `[Authorize(Policy = ...)]`

## Phase 5: User Story 4 - Keep administration possible (P2)

- [x] T014 [US4] Tests: first sign-in becomes Administrator, second does not, last member removal rejected in `Slotter.Tests/AdministratorBootstrapTests.cs` and `Slotter.Tests/RoleServiceTests.cs`
- [x] T015 [US4] `AdministratorBootstrap` in `Slotter/Roles/AdministratorBootstrap.cs`; `AppSignInManager` in `Slotter/Authentication/AppSignInManager.cs`, registered in `Slotter/Program.cs`
- [x] T016 [US4] Last-administrator guard for self-deletion in `Slotter/Components/Account/Pages/Manage/DeletePersonalData.razor`

## Phase 6: User Story 5 - Delete roles safely (P2)

- [x] T017 [US5] Tests: delete unassigned, delete assigned removes assignments, members listed in `Slotter.Tests/RoleServiceTests.cs`
- [x] T018 [US5] `DeleteAsync`, `GetMembersAsync` in `Slotter/Roles/RoleService.cs`; confirmation naming users (≤ 10, then "and N more") in `Slotter/Components/Pages/Roles/Index.razor`

## Phase 7: Polish

- [x] T019 [P] Decision 013 (supersedes 012) in `docs/decisions.md`
- [x] T020 [P] All new strings in `Slotter/Resources/AppStrings.resx` and `.de.resx`
- [ ] T021 Build, `dotnet test`, quickstart.md manual validation in browser

Story 6 (booking for others): not implemented (spec Clarifications).

## Dependencies

Phase 1 → Stories 1–5. US2 needs US1 (roles exist). US4 needs US2 (membership commands).
