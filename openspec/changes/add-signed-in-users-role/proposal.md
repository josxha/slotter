# Proposal

## Why

New accounts hold no role, so an administrator has to assign a role to every new user before they can book for themselves. There is no way to grant permissions to all signed-in users at once (issue #108).

## What Changes

- New built-in role `Signed-in users`. Every signed-in user holds it, including accounts created later through local registration, LDAP or OIDC. Visitors who are not signed in do not.
- By default the role has no permission, so existing installations keep their behavior.
- Users with "Manage roles" can change its permissions like those of any role (with the existing rule that they must hold every permission they grant).
- Its name cannot be changed, it cannot be deleted or copied, and members cannot be added or removed.
- `Administrator` and `Signed-in users` are specified together as built-in roles: shared rules once, differences in permissions and membership per role.
- It can be selected wherever roles are selected for access (booking access, role schedules, option values, event registration access, announcements), but not as completion role of an event and not in the role selection of the user form.
- Role pages show the role second in the list with "all signed-in users" instead of a member count, and the role form shows a hint instead of a member list.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `access-control`: a user's permissions include those of the new role; "Built-in administrator role" becomes "Built-in roles" and covers both roles.
- `role-management-ui`: role list, role form, member management and delete action for the new role.
- `event-registration`: the new role cannot be the completion role.
- `user-management`: the new role is not assignable on accounts.

## Impact

- `Slotter/Authorization`: one definition of built-in roles replaces the name checks of `Administrator`; permissions and role membership include the new role.
- Every query of a user's roles (resources, option values, role schedules, event registration, announcements and announcement emails) includes the new role.
- EF Core migration that seeds the role with a fixed id.
- Role pages, user form, event form; resx entries (en, de).
- Unit, bUnit and acceptance tests; `docs/features/` page on roles.
