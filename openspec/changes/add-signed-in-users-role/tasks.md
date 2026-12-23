# Tasks

## 1. Role and permissions

- [x] 1.1 Add `BuiltInRoles` (id, name, `HoldsAllPermissions`, `ImplicitMembers`) and replace every `NormalizedAdministrator` name check with it; verify with the existing administrator tests and a grep that finds `NormalizedAdministrator` only in `BuiltInRoles`
- [x] 1.2 Seed every entry of `BuiltInRoles` (fixed ids) and migration `AddSignedInUsersRole` (renames a conflicting custom role); verify with a migration test on a database that has a role named `Signed-in users`
- [x] 1.3 Add `UserRoleQueries` (role ids of a user incl. the new role) and use it in `PermissionStore`; verify with `PermissionStoreTests` (no assigned role, union, administrator unchanged)
- [x] 1.4 `RoleRules`/`RoleService` use the flags of `BuiltInRoles`, no rename, delete, copy, member add/remove for the new role, permission changes allowed with the pass-on rule; verify with `RoleServiceTests`

## 2. Role holders in features

- [x] 2.1 Switch resource booking access, role schedules and option value access to `UserRoleQueries`; verify with `ResourceServiceTests` and the option value tests (role restricted to `Signed-in users`)
- [x] 2.2 Event registration access uses the new query; completion role rejects `Signed-in users`; verify with `EventRegistrationServiceTests` and `EventServiceTests`
- [x] 2.3 Announcements for a role and announcement emails treat the new role as all accounts; verify with `AnnouncementServiceTests` and `AnnouncementEmailSenderTests`
- [x] 2.4 User form: `Signed-in users` not offered and rejected by `UserAdminService`; verify with `UserAdminServiceTests`

## 3. UI

- [x] 3.1 Role list: role second, "all signed-in users" instead of member count, no delete or copy; role form: name read-only, permissions editable, hint instead of members; resx en/de; verify with bUnit tests of the role pages
- [x] 3.2 Event form completion role and user form role selection omit the role; verify with bUnit tests

## 4. Acceptance tests and docs

- [x] 4.1 Bind the new and changed scenarios of this change and list them in `covered-scenarios.txt`; verify by running those scenarios locally
- [x] 4.2 Describe the role in the roles feature page in `docs/features/`; verify with the strict docs build
- [x] 4.3 Screenshots of `/roles` and the `Signed-in users` form for the pull request

## Workflow follow-up

- AI review, the person tries the pull request and confirms.
- Archive the change (`/openspec-archive-change`), update spec links in `docs/`, then mark the pull request ready.
