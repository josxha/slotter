# Implementation Plan: Manage Roles

**Branch**: `sdd/speckit-uc02` | **Date**: 2026-12-03 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/002-role-management/spec.md`

## Summary

Roles with permissions from a fixed catalog, assigned to users. Stored in the existing Identity
tables (`AspNetRoles`, `AspNetRoleClaims`, `AspNetUserRoles`). One authorization policy per
permission; the handler reads the user's roles from the database on every check (FR-007).
System role "Administrator" holds all permissions, is seeded by migration and gets its first
member at the first sign-in (FR-016). The configured administrator list is removed. Pages:
roles list/editor and user role assignment, visible with "Manage roles". Story 6 is not
implemented (spec: recorded only).

## Technical Context

**Language/Version**: C# 14, .NET 10

**Primary Dependencies**: ASP.NET Core Identity, Blazor (Interactive Server), EF Core 10, MudBlazor 9.11

**Storage**: SQLite via EF Core; migration `AddRoleManagement` (role columns, seeded Administrator)

**Testing**: xUnit `Slotter.Tests` (service and handler tests on SQLite in-memory)

**Target Platform**: Linux container (existing Dockerfile)

**Project Type**: Web application (single Blazor project)

**Performance Goals**: Permission check ≤ 1 indexed query; user search over 5,000 users < 200 ms

**Constraints**: All texts en/de; changes effective without new sign-in (FR-007)

**Scale/Scope**: ≤ 20 roles, ≤ 5,000 users; 2 pages, 2 dialogs

## Constitution Check

| Principle | Check | Result |
|---|---|---|
| I English source, bilingual UI | Code/docs English; permission names, texts in both resx | Pass |
| II Server-side authorization | `RoleService` checks `ManageRoles` before every command; `OpeningHoursService` unchanged, policy now role-based; pages `[Authorize(Policy)]` | Pass |
| III Rules in one place, tested | Role rules (name, system role, last administrator, concurrency) in `RoleService`; bootstrap in `AdministratorBootstrap`; xUnit tests per rule | Pass |
| IV Simplicity | Identity role tables reused, no new dependency; decision 013 recorded | Pass |
| V Safe data changes | Confirmation for removal and delete (names affected users); migration; last-admin guard | Pass |

Re-check after design: Pass.

## Project Structure

### Documentation (this feature)

```text
specs/002-role-management/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/ui-routes.md
└── tasks.md
```

### Source Code (repository root)

```text
Slotter/
├── Authorization/
│   ├── Permissions.cs              # catalog: key, resource names (FR-004)
│   ├── Policies.cs                 # one policy per permission
│   ├── PermissionHandler.cs        # DB lookup of the user's permissions (FR-006, FR-007)
│   └── AdministratorHandler.cs     # removed
├── Roles/
│   ├── RoleService.cs              # commands + queries, rules FR-001..FR-016
│   ├── RoleInput.cs                # editor model
│   └── AdministratorBootstrap.cs   # first sign-in becomes Administrator (FR-016)
├── Authentication/AppSignInManager.cs  # calls bootstrap on every sign-in
├── Data/ApplicationRole.cs         # IdentityRole + Description, IsSystem
├── Data/ApplicationDbContext.cs    # role type, seed Administrator
├── Data/Migrations/*_AddRoleManagement.cs
├── Components/Pages/Roles/
│   ├── Index.razor                 # roles list + delete
│   ├── RoleDialog.razor            # create/edit
│   └── Users.razor                 # search users, assign/remove roles
└── Components/Layout/NavMenu.razor # "Roles" entry only with permission
Slotter.Tests/
├── RoleServiceTests.cs
├── PermissionHandlerTests.cs
├── AdministratorBootstrapTests.cs
└── OpeningHoursServiceTests.cs     # switched from config list to roles
```

**Structure Decision**: Feature folder `Slotter/Roles/`; authorization primitives stay in
`Slotter/Authorization/`.

## Complexity Tracking

None.
