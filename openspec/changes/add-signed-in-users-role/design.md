# Design

## Context

Permissions come from `AspNetRoleClaims` of the roles in `AspNetUserRoles` (`PermissionStore`). `Administrator` is seeded with a fixed id and special-cased by its normalized name (`RoleRules.IsBuiltIn`). About ten services read a user's role ids directly from `UserRoles` (resource access, role schedules, option values, event registration, announcements, announcement emails).

## Goals / Non-Goals

**Goals:**
- One place that answers "which role ids does this user hold", including `Signed-in users`.
- No stored membership rows for the new role.

**Non-Goals:**
- Permissions for visitors who are not signed in.
- A configurable default role for new accounts.

## Decisions

### Implicit membership, seeded role

The role is a row in `AspNetRoles` with a fixed id (`ApplicationDbContext.SignedInUsersRoleId`), seeded like `Administrator`, so its permissions are ordinary role claims and other entities can reference it by id. Membership is computed: every account holds it, no `AspNetUserRoles` rows exist for it.

Alternative: store a membership row for every account and add one on account creation. Rejected: needs a backfill, a hook in every account creation path (local, LDAP, OIDC, admin form), and can drift.

Deactivated accounts cannot sign in, so they need no exception.

### Central role query

A `UserRoleQueries` extension on `ApplicationDbContext` returns a user's role ids (`UserRoles` plus `SignedInUsersRoleId`) as `IQueryable<string>`. All services that read `UserRoles` for one user switch to it. `PermissionStore` adds the role's claims to the union. Queries "all holders of role X" (announcement emails, role member count) treat `SignedInUsersRoleId` as "all accounts".

### One definition of built-in roles

`BuiltInRoles` lists both roles, each with its fixed id, name and two flags: `HoldsAllPermissions` (`Administrator`) and `ImplicitMembers` (`Signed-in users`). It replaces the name comparisons with `Roles.NormalizedAdministrator` (about 33 places, among them `PermissionStore`, `RoleService`, `RoleRules`, `AdministratorQueries`, `SlotterUserManager`, event, backup and cleanup services) with checks by id:

- built in → name read-only, not deletable, not copyable, listed first;
- `HoldsAllPermissions` → permissions read-only, every catalog permission, booking access and option values always allowed;
- `ImplicitMembers` → no member add/remove, not in the user form role selection, not a completion role.

Rules that only concern administrators (at least one active administrator, admin-only account changes) keep using the administrator id. Permission changes keep the existing pass-on rule (`CanPassOn`).

Alternative: keep `Administrator` as is and add a second set of special cases for the new role. Rejected: doubles the name checks and lets the two roles drift.

### Name

Stored and shown as `Signed-in users`, not translated, like `Administrator`. The unique name index keeps users from creating a second role with that name.

## Risks / Trade-offs

- [A name check of `Administrator` is missed while moving to `BuiltInRoles`] → grep for `NormalizedAdministrator` must find only `BuiltInRoles`; existing administrator tests stay unchanged and must pass.
- [A service keeps reading `UserRoles` directly and misses the role] → grep for `UserRoles` in review; tests per affected service (resource access, option values, role schedules, registration access, announcements).
- [An existing installation already has a custom role named `Signed-in users`] → the migration renames it to `Signed-in users (custom)` before seeding, so the unique index holds.
- [A backup taken before this change is restored] → the restore renames a backup role with the name of a built-in role the same way, drops stored members of `Signed-in users` and never deletes a built-in role, also with "delete missing".
- [Granting a management permission to everyone by mistake] → only users holding that permission can grant it; the role form shows the hint that every signed-in user holds the role.

## Migration Plan

EF Core migration `AddSignedInUsersRole`: rename a conflicting custom role (`UPDATE` on `NormalizedName`), then insert the seeded role. Rollback deletes the role and its permissions; it fails while resources, option values, events or announcements still reference the role.
