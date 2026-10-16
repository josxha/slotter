---

description: "Task list for RBAC milestone 1"
---

# Tasks: Role-based permissions (RBAC), milestone 1

**Input**: Design documents from `/specs/003-rbac/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/

**Tests**: Not requested; validation follows quickstart.md.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1–US4)

## Phase 1: Setup

- [x] T001 Enable Identity roles (`AddRoles<IdentityRole>()`) and switch to `AddDbContextFactory` in `Slotter/Program.cs`

## Phase 2: Foundational

- [x] T002 [P] Add `Slotter/Data/Permission.cs` and `Slotter/Data/RolePermission.cs` and map them in `Slotter/Data/ApplicationDbContext.cs`
- [x] T003 Add migration `AddPermissions` in `Slotter/Data/Migrations/`
- [x] T004 [P] Add the catalog `Slotter/Authorization/Permissions.cs`, `RbacDefaults.cs`, `RbacOptions.cs`
- [x] T005 Add `IPermissionService`/`PermissionService` in `Slotter/Authorization/`

**Checkpoint**: Schema and permission lookup in place.

---

## Phase 3: User Story 1 - Administrator role exists from the start (Priority: P1) 🎯 MVP

- [x] T006 [US1] Add `Slotter/Authorization/RbacSeeder.cs` (catalog sync, `Admin` role, configured admins, skip on pending migrations)
- [x] T007 [US1] Register services and run the seeder in `Slotter/Authorization/AuthorizationExtensions.cs` and `Slotter/Program.cs`; add `Rbac:AdminUsers` to `Slotter/appsettings.json`

---

## Phase 4: User Story 3 - Access is enforced by permissions (Priority: P1)

- [x] T008 [P] [US3] Add `PermissionRequirement`, `PermissionAuthorizationHandler`, `PermissionPolicyProvider`, `RequirePermissionAttribute` in `Slotter/Authorization/`
- [x] T009 [US3] Show the access-denied message for signed-in users in `Slotter/Components/Routes.razor`

---

## Phase 5: User Story 2 - Manage roles and their permissions (Priority: P1)

- [x] T010 [US2] Add `Slotter/Authorization/RoleManagementService.cs` (create, rename, delete, set permissions, audit log)
- [x] T011 [US2] Add `Slotter/Components/Pages/Admin/Roles.razor` at `/admin/roles`
- [x] T012 [US2] Add the "Roles" entry behind the permission policy in `Slotter/Components/Layout/NavMenu.razor`
- [x] T013 [US2] Add all new texts to `Slotter/Resources/AppStrings.resx` and `AppStrings.de.resx`

---

## Phase 6: User Story 4 - No self-escalation (Priority: P2)

- [x] T014 [US4] Enforce the delegation rule and the protected `Admin` role in `RoleManagementService`; disable non-grantable checkboxes in `Roles.razor`

---

## Phase 7: Polish & Cross-Cutting Concerns

- [x] T015 Record the RBAC decisions in `docs/decisions.md`
- [x] T016 Build with no new warnings and run quickstart.md validation (fresh database, both languages)

## Dependencies & Execution Order

- T001–T005 before all stories; T006 after T003/T005; T010 after T005 and T008; T011–T014 after T010.
- T016 runs last.

## Notes

- Quickstart validated on 2026-10-16 against a fresh SQLite database with a headless browser. The
  test user's role membership was inserted directly into that scratch database, because assigning
  roles to users has no UI yet (next milestone).
