# Route contract changes

## Added

| Method | Path | Access | Purpose |
|---|---|---|---|
| GET | `/admin/roles` | `Permission:Roles.Manage` | Role and role-permission management (interactive) |

Anonymous visitors are redirected to `/account/login?ReturnUrl=...`; signed-in users without the
permission see the access-denied message on the same URL.

## Authorization policies

`Permission:<name>` for every name in `Permissions.All` (`Roles.Manage`, `Users.Manage`,
`EmailTemplates.Edit`, `Resources.Manage`).

## Configuration

| Key | Type | Default | Purpose |
|---|---|---|---|
| `Rbac:AdminUsers` | string[] | `[]` | User names or emails added to `Admin` on startup |
