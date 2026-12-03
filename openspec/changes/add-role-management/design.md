# Design

## Context

- Identity roles are enabled (`AddRoles<IdentityRole>`). Policies per permission exist in `Permissions.cs` and require role `Administrator` (decision 012).
- `AdministratorSeeder` adds `Administrator` to configured accounts at every startup and never removes it.
- Accounts are created in `Register.razor`, `ExternalLogin.razor` and `LdapUserSync`, all through `UserManager<ApplicationUser>.CreateAsync`.
- Role claims are put into the auth cookie at sign-in. The revalidating state provider checks the security stamp every 30 minutes only for interactive circuits.
- The legacy system attaches roles to groups (Ist UC02-R02). Slotter has no groups yet.

## Goals / Non-Goals

**Goals:**
- Permissions resolved from the database on each check, so changes apply without sign-in.
- Pages keep `[Authorize(Policy = Permissions.X)]`; no page changes for existing features.
- No new tables.

**Non-Goals:**
- Groups and group-based role assignment.
- Caching across requests.
- Optimistic concurrency for role edits.

## Decisions

### D1 Permissions as Identity role claims
Store each permission of a role as a row in `AspNetRoleClaims` with claim type `slotter:permission` and the permission name as value.
- Alternative: own `RolePermissions` table. Rejected: duplicates what Identity provides; `RoleManager.AddClaimAsync`/`RemoveClaimAsync` already exist.
- Unknown permission values (e.g. after a permission is removed from code) are ignored on read and dropped when the role is saved.

### D2 Database lookup per authorization check
One `IAuthorizationRequirement` `PermissionRequirement(name)` per policy. `PermissionHandler` reads the user id from the principal and queries, in one SQL statement, whether the user holds `Administrator` or a role with a claim for the permission. Result is cached in a scoped dictionary for the current request or circuit render pass (`PermissionCache`, scoped).
- Alternative: role claims in the cookie (Identity default). Rejected: changes need sign-in again or a security-stamp refresh; requirement "Changes take effect immediately" fails.
- Alternative: update security stamp on change and shorten revalidation. Rejected: still delayed and signs users out of other sessions.
- Blazor Server: a scoped service lives for the circuit, so the cache would go stale. `PermissionCache` therefore keeps entries for at most 5 seconds. Pages re-evaluate on navigation; `AuthorizeView` re-evaluates on render.

### D3 Administrator is implicit
`Administrator` has no permission claims. The handler treats membership as holding every permission. This makes new permissions available without data migration.

### D4 Users hold roles directly
Assignment uses `AspNetUserRoles` via `UserManager.AddToRoleAsync`/`RemoveFromRoleAsync`.
- Alternative: groups as in the legacy system. Deferred: groups are needed for resource booking rights and belong to the resources use case. Roles can later be assigned to groups without changing the permission check contract.

### D5 RoleService in `Slotter/Authorization`
`RoleService` holds all rules: name validation, uniqueness (via `NormalizedName`), built-in protection, last-administrator check, logging. It uses `RoleManager`/`UserManager` and returns a result type with error codes that the UI maps to localized messages. The name and permission rules (`RoleRules`) are pure functions without EF Core, unit-tested.

### D6 Last-administrator check in a transaction
Removing a member of `Administrator` runs count-and-remove in one database transaction. SQLite serializes writers, so two concurrent removals cannot both pass the count.

### D7 First account becomes administrator
`SlotterUserManager : UserManager<ApplicationUser>` overrides `CreateAsync`: after a successful create it adds `Administrator` if the user count is 1. All creation paths use `UserManager`, so no page changes. `DeleteAsync` rejects deleting the last administrator's account (self-service account deletion), keeping requirement "At least one administrator". The `Administrator` role row is created by a migration (`SeedAdministratorRole`, fixed id) instead of at startup. `AdministratorSeeder`, `AuthorizationSettings` and the `Authorization` section in `appsettings.json` are removed. Decision 012 is superseded by a new entry.
- Alternative: keep the configuration list as fallback. Rejected by review: one mechanism only.
- Alternative: assign in each creation path. Rejected: three places to keep in sync.

### D9 Administrator membership guarded separately
`AddMemberAsync`/`RemoveMemberAsync` on `Administrator` additionally require the actor to be an administrator. Without this, "manage roles" equals `Administrator` (join it, remove others). "manage roles" still allows granting any catalog permission to oneself through another role; its description says so.
- Alternative: document "manage roles" as super-user permission. Rejected: future permissions would reach every role manager.

### D10 Serialized first-account and last-administrator checks
`SlotterUserManager.CreateAsync` and `DeleteAsync` run create/delete and the check in one transaction. Microsoft.Data.Sqlite opens transactions with `BEGIN IMMEDIATE`, so the write lock is taken first and concurrent calls are serialized.

### D11 Unicode-aware `lower()` in SQLite
SQLite's built-in `lower()` folds ASCII only. `SqliteFunctions` registers .NET `ToLowerInvariant`/`ToUpperInvariant` as `lower`/`upper` on every opened connection (EF Core interceptor). User search uses `ToLower()` in LINQ.
- Alternative: filter users in memory. Rejected: loads all users per keystroke.

### D8 UI structure
- `/roles`: list (`MudTable`), "New role" button, delete action with `MudMessageBox` confirmation stating member count.
- `/roles/new`, `/roles/{id}`: form with name, permission checkboxes (name + description from resx keys `Permission_<Name>` and `Permission_<Name>_Description`), members table with remove action and confirmation, `MudAutocomplete` user search (min. 2 characters, max. 20 results). Members section is shown after the role is first saved.
- Member add/remove saves immediately; name and permissions save with the form button.
- Permission `ManageRoles` guards all role pages.
- Navigation: `AdminNavGroup` lists management pages (permission, link, icon, label) under "Administration"; it evaluates each permission via `IAuthorizationService` on render and on navigation. New management pages add one entry there.

## Risks / Trade-offs

- [One extra query per authorization check] → Scoped cache with 5-second lifetime; queries hit indexed Identity tables.
- [An admin removes their own `ManageRoles` access via another role] → `Administrator` always keeps it; at least one administrator exists.
- [Interactive circuit shows a menu entry until next render after a permission is removed] → Page access is checked again on navigation; actions in services re-check the permission.
- [First account on a public instance is created by an unintended person] → Operators create their account before opening the instance; documented in the decision.
- [A mistyped email on the first local account binds `Administrator` to an account that cannot sign in] → Operator creates the first account via LDAP or checks the address; recovery needs a database edit. Documented in decision 014.
- [Concurrent edits of the same role are last write wins] → Same as decision 013; acceptable for few administrators.

## Migration Plan

- Migration `SeedAdministratorRole` inserts the role only if no role with normalized name `ADMINISTRATOR` exists. Existing members stay members.
- `Authorization:Administrators` in existing configuration is ignored.
- Rollback: previous version re-adds configured accounts to `Administrator` at startup and ignores role claims.
