# Data Model: Role-based permissions (RBAC), milestone 1

## Permissions (new)

| Field | Type | Notes |
|---|---|---|
| Id (PK) | int | Auto-increment |
| Name | text(128) | Unique, e.g. `Users.Manage`; synchronized from `Permissions.All` |

## RolePermissions (new)

| Field | Type | Notes |
|---|---|---|
| RoleId (PK, FK → AspNetRoles.Id) | text | Cascade delete |
| PermissionId (PK, FK → Permissions.Id) | int | Cascade delete; indexed |

The composite key prevents duplicate assignments.

## Existing Identity tables now in use

- `AspNetRoles`: roles; `Admin` is created on startup.
- `AspNetUserRoles`: membership; configured admins are added on startup.

Created by migration `AddPermissions`.
