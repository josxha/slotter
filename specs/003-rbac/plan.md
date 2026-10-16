# Implementation Plan: Role-based permissions (RBAC), milestone 1

**Branch**: `claude/project-thread-c0fu2a` | **Date**: 2026-10-16 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/003-rbac/spec.md`

## Summary

Add a code-defined permission catalog stored in two new tables (`Permissions`, `RolePermissions`),
enable Identity roles, and enforce permissions through `Permission:<name>` policies built on demand
by a custom policy provider and checked by a handler that queries the database through
`IPermissionService` (short-lived contexts from `IDbContextFactory`). A startup seeder keeps the
catalog and the protected `Admin` role in sync and adds configured users to `Admin`. A new page
`/admin/roles` lets users with `Roles.Manage` create, rename and delete roles and set their
permissions; every operation is re-checked on the server and limited to permissions the caller holds.

## Technical Context

**Language/Version**: C# / .NET 10

**Primary Dependencies**: Blazor Web App (Interactive Server), MudBlazor 9.11.0, ASP.NET Core
Identity, EF Core 10

**Storage**: SQLite via EF Core (owner decision: stay on SQLite for now)

**Testing**: No test project; validation via build and the running app (see quickstart.md)

**Target Platform**: ASP.NET Core server, modern browsers

**Project Type**: Web application (single Blazor Server project `Slotter/`)

**Performance Goals**: One indexed query per authorization check; no caching in this milestone

**Constraints**: Permission changes must apply without signing in again; no hard-coded role names in
authorization attributes

**Scale/Scope**: ~12 new files, ~8 changed files, 1 migration

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Check | Status |
|---|---|---|
| I. MudBlazor First | Role page uses `MudGrid`, `MudList`, `MudCheckBox`, `MudTextField`, message box and snackbar; no custom CSS | Pass |
| II. Lowercase kebab-case URLs | New route `/admin/roles`; nav link `admin/roles` | Pass |
| III. Localized UI | All texts incl. permission names/descriptions in both resx files; errors start with "Error:"/"Fehler:"; formal "Sie" | Pass |
| IV. EF Core migrations | Tables added via migration `AddPermissions`; data is seeded by the app, not by hand | Pass |
| V. Clean builds | Build stays at the 6 existing NuGet advisory warnings; no `!` operator added | Pass |

Post-design re-check: Pass, no violations.

## Project Structure

### Documentation (this feature)

```text
specs/003-rbac/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── routes.md
├── checklists/
│   └── requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
Slotter/
├── Program.cs                                   # AddRoles, AddDbContextFactory, AddPermissionAuthorization, seeding
├── appsettings.json                             # Rbac:AdminUsers
├── Authorization/                               # NEW
│   ├── AuthorizationExtensions.cs               # DI registration + SeedRbacAsync
│   ├── IPermissionService.cs / PermissionService.cs
│   ├── PermissionAuthorizationHandler.cs
│   ├── PermissionPolicyProvider.cs
│   ├── PermissionRequirement.cs
│   ├── Permissions.cs                           # catalog
│   ├── RbacDefaults.cs / RbacOptions.cs
│   ├── RbacSeeder.cs
│   ├── RequirePermissionAttribute.cs
│   └── RoleManagementService.cs
├── Components/
│   ├── Routes.razor                             # access-denied message for signed-in users
│   ├── Layout/NavMenu.razor                     # "Roles" entry behind the permission policy
│   └── Pages/Admin/Roles.razor                  # NEW: /admin/roles
├── Data/
│   ├── ApplicationDbContext.cs                  # new DbSets and mapping
│   ├── Permission.cs / RolePermission.cs        # NEW
│   └── Migrations/<timestamp>_AddPermissions.cs # NEW
└── Resources/AppStrings(.de).resx               # new texts
```

**Structure Decision**: Single existing Blazor project; authorization code in a new `Authorization/`
folder next to `Authentication/`.

## Complexity Tracking

No constitution violations.
