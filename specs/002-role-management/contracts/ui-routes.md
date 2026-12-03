# UI Contract: Roles

| Route | Access | Purpose |
|---|---|---|
| `/roles` | `ManageRoles` | Roles with permissions and user count; create, edit, delete (Stories 1, 5) |
| `/roles/users` | `ManageRoles` | Search users, show and change their roles (Story 2) |

Navigation: group "Administration" with one entry per held permission ("Opening hours", "Roles", "Assign roles"); hidden without any. Users without "Manage opening hours" see "Opening hours" at top level (read-only). Re-evaluated on every navigation. Without permission, pages show "access denied" (FR-011).

`RoleService` (all methods take the `ClaimsPrincipal`; without `ManageRoles` queries throw
`UnauthorizedAccessException`, commands return `Roles_Error_AccessDenied`): `ListAsync`,
`SaveAsync(RoleInput)`, `DeleteAsync(id, expectedMembers)`,
`GetMembersAsync(id)`, `SearchUsersAsync(text)`, `AddToRoleAsync(userId, roleId)`,
`RemoveFromRoleAsync(userId, roleId)`. Results carry error message keys (name in use, conflict,
system role, last administrator, not found).

`AccountDeletion.DeleteAsync(userId)`: deleted, not found or last administrator (FR-014).

`AdministratorBootstrap.TryAssignAsync(userId)`: adds the user to "Administrator" when it has
no members; returns whether it did.

Configuration: `Authorization:Administrators` removed.
