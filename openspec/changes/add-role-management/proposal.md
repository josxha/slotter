# Proposal

## Why

Access to management functions is controlled by one interim `Administrator` role, assigned at startup from a user name list in the configuration. Operators cannot grant single functions to staff (e.g. student assistants) and must edit configuration and restart to change who is administrator. The legacy system (Booked Scheduler) had four fixed roles with fixed rights and no way to define roles or assign permissions.

## What Changes

- **Permission catalog** defined in code. Each management function has one permission. Initial permissions: "manage opening hours", "manage roles". Later features add their own.
- **Roles** can be created, renamed and deleted. Each role has a set of permissions.
- **Role assignment** directly to users. A user's permissions are the union of the permissions of all their roles.
- **Built-in role `Administrator`**: always holds all permissions, cannot be renamed or deleted, and must keep at least one member.
- **Immediate effect**: changes to roles, permissions and assignments apply to the next page request or render without signing in again.
- **First account becomes administrator**: the first user account created gets `Administrator`.
- **BREAKING**: configuration section `Authorization:Administrators` is removed. Existing role members stay.
- **Management UI** in English and German: role list, role form with permissions and members, user search to add members, confirmation before removing a member or deleting a role.
- **Navigation** shows only entries the user has a permission for.
- Out of scope: groups, resource booking rights, booking for other users (including the check that the other person may book the resource), delegated administration of groups, user management, audit log UI, CSV import/export.

## Capabilities

### New Capabilities
- `access-control`: Permission catalog, roles, role assignment, permission evaluation, built-in administrator role, first account as administrator.
- `role-management-ui`: Pages to manage roles, their permissions and members; navigation filtering.

### Modified Capabilities
- `opening-hours-management-ui`: Requirement "Permission to manage opening hours" no longer grants the permission through the configured `Administrator` role but through any role holding it. The capability exists only in the unarchived change `add-opening-hours-management`; that change must be archived before this one.

## Impact

- `Slotter/Authorization`: permission catalog, authorization handler, role service, first-account assignment; `AdministratorSeeder` and `AuthorizationSettings` removed.
- Data: permissions stored as Identity role claims (`AspNetRoleClaims`); no new tables. Migration only if a column or index changes.
- Blazor pages in `Slotter/Components/Pages/Roles`, nav entry, resx strings (en, de).
- Tests in `Slotter.Tests`; `AdministratorSeederTests` replaced by first-account tests.
- `docs/decisions.md`: new entry superseding 012.
