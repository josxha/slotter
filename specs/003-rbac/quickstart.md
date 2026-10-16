# Quickstart: Validate RBAC milestone 1

## Prerequisites

- .NET 10 SDK, `dotnet-ef` tool
- Repository root as working directory

## Steps

1. Build: `dotnet build Slotter.slnx` → 0 errors, no new warnings.
2. Apply migration: `dotnet ef database update --project Slotter` → tables `Permissions` and
   `RolePermissions` exist.
3. Configure the first admin, e.g. `dotnet user-secrets set "Rbac:AdminUsers:0" "you@example.com" --project Slotter`.
4. Run: `dotnet run --project Slotter --launch-profile http`, register and confirm that account,
   then restart the app so it is added to `Admin`.

## Expected outcomes

| Check | Expected |
|---|---|
| Log on start | `Created role Admin`, `Granted ... to role Admin`, `Audit: added user ... to role Admin` |
| Second start | No new rows, no "Added/Granted" lines |
| Admin: navigation | "Roles" entry → `/admin/roles` |
| `Admin` role selected | Info alert, all permissions ticked and disabled, delete disabled |
| Create role, tick permission, save, reload | Assignment persists; snackbar "Permissions saved." |
| Create role with existing name (other case) | "Error: A role with this name already exists." |
| Delete role, confirm | Role gone from the list |
| Other user without permission opens `/admin/roles` | Access denied, no "Roles" entry |
| Anonymous opens `/admin/roles` | Redirect to login |
| Give that user a role with only "Manage roles", navigate again | Page opens without re-login; other checkboxes disabled with hint |
| German (`DE` in the app bar) | All texts German |
