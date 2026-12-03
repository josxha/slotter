# UI Contract: Roles

| Route | Access | Purpose |
|---|---|---|
| `/roles` | `ManageRoles` | Roles with permissions and user count; create, edit, delete (Stories 1, 5) |
| `/roles/users` | `ManageRoles` | Search users, show and change their roles (Story 2) |

Navigation: "Roles" entry only with `ManageRoles` (FR-011). Without permission: "access denied".

`RoleService` (all methods take the `ClaimsPrincipal`, throw `UnauthorizedAccessException`
without `ManageRoles`): `ListAsync`, `SaveAsync(RoleInput)`, `DeleteAsync(id)`,
`GetMembersAsync(id)`, `SearchUsersAsync(text)`, `AddToRoleAsync(userId, roleId)`,
`RemoveFromRoleAsync(userId, roleId)`. Results carry error message keys (name in use, conflict,
system role, last administrator, not found).

`AdministratorBootstrap.TryAssignAsync(userId)`: adds the user to "Administrator" when it has
no members; returns whether it did.

Configuration: `Authorization:Administrators` removed.
