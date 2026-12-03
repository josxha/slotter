# Data Model: Manage Roles

## Permission (code, not stored)

| Key | Resource key (name / description) |
|---|---|
| `ManageRoles` | `Permission_ManageRoles`, `Permission_ManageRoles_Description` |
| `ManageOpeningHours` | `Permission_ManageOpeningHours`, `Permission_ManageOpeningHours_Description` |

Later features add entries; the policy name equals the key.

## ApplicationRole (`AspNetRoles`)

| Field | Rule |
|---|---|
| `Id` | string; `administrator` for the system role, else GUID |
| `Name` | required, trimmed, ≤ 64 chars |
| `NormalizedName` | upper-case invariant; unique (existing Identity index) |
| `Description` | optional, ≤ 256 chars |
| `IsSystem` | true only for "Administrator"; cannot be renamed, deleted or get permission changes |
| `ConcurrencyStamp` | changes on every save (FR-015) |

## Role permission (`AspNetRoleClaims`)

`RoleId`, `ClaimType = "permission"`, `ClaimValue = permission key`. Unknown keys are ignored.

## Role assignment (`AspNetUserRoles`)

`UserId`, `RoleId`. Cascade on user or role delete. "Administrator" keeps ≥ 1 row (FR-014).

## Derived: user permissions

Union of the permission rows of the user's roles; all keys if the user is in "Administrator".
