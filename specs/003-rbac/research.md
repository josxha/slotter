# Research: Role-based permissions (RBAC), milestone 1

## Where permissions are evaluated

- **Decision**: Check the database on every authorization (`PermissionService`), not claims in the
  cookie.
- **Rationale**: Changes apply on the next check without signing in again (SC-004); the queries are
  small joins over indexed keys.
- **Alternatives considered**: Permission claims added at sign-in (stale until re-login or security
  stamp refresh); an in-memory cache (needs invalidation; deferred until it is needed).

## Database contexts on Blazor Server

- **Decision**: Register `AddDbContextFactory<ApplicationDbContext>` instead of `AddDbContext`.
  `PermissionService` and `RoleManagementService` create one context per call.
- **Rationale**: A circuit-scoped context lives as long as the browser tab and would cache tracked
  entities and miss other users' changes. `AddDbContextFactory` also registers the context as
  scoped, so Identity's stores keep working unchanged.
- **Alternatives considered**: Keeping `AddDbContext` and creating scopes manually (more code, same
  effect).

## Policies

- **Decision**: `PermissionPolicyProvider` derives from `DefaultAuthorizationPolicyProvider` and
  builds `Permission:<name>` policies (authenticated user + `PermissionRequirement`) on demand.
  Pages use `[RequirePermission(Permissions.X)]`, a subclass of `AuthorizeAttribute`, which Blazor's
  `AuthorizeRouteView` honours; `AuthorizeView` uses `Permissions.Policy(...)`.
- **Rationale**: No per-permission registration, no role names in attributes.

## Seeding

- **Decision**: An idempotent startup step (`RbacSeeder`) synchronizes the catalog (adds new, removes
  stale permissions), ensures the `Admin` role with every permission, and adds the users in
  `Rbac:AdminUsers` (user name or email) to `Admin`. It is skipped with a warning while migrations
  are pending, because the app does not migrate automatically.
- **Rationale**: The catalog lives in code (owner: "beim ersten Start werden Standardrollen
  angelegt"); new permissions need no migration. Configuration bootstraps the first administrator
  until user-role assignment has a UI.
- **Alternatives considered**: `HasData` in migrations (every new permission needs a migration;
  cannot assign users); first registered user becomes admin (race on public instances).

## Delegation and protection

- **Decision**: A caller can add or remove only permissions they hold; `Admin` is read-only and
  cannot be deleted. Checks live in `RoleManagementService`, not in the page.
- **Rationale**: Prevents self-escalation through role editing; `Admin` cannot be emptied, so the
  system cannot lock itself out.

## Auditing

- **Decision**: Structured `Audit:` log entries (actor, action, role, details) for every change.
- **Rationale**: Meets "audit sensitive changes" for this milestone without a new table; a persistent
  audit trail is a follow-up.
