# Tasks

## 1. Permissions and view model

- [x] 1.1 Add `ViewAsRoles` and `ViewAsUsers` to `Permissions` (All, category UsersAndRoles) with resx names and descriptions (en, de); verify with `PermissionsTests` and the permission catalog acceptance scenario.
- [x] 1.2 Add the view claims and a `CurrentView` scoped service (circuit authentication state, else HTTP); verify with `ViewServiceTests`.
- [x] 1.3 Add `ViewService` to check eligibility (permission, no nested view, active account, not self, `CanPassOn`, roles exist, `Signed-in users` not selectable) and build the view principal; verify with `ViewServiceTests`.

## 2. Role resolution

- [x] 2.1 Move `RoleIdsOfAsync` into `PermissionStore`, which honours a view as roles for the current user; switch all callers; verify with `ViewServiceTests` and the tests of resources, option values, event registration and announcements in a view.
- [x] 2.2 Make `PermissionStore` (permissions, administrator check) honour the view (`PermissionCache` lives per request or circuit, and views start with a new page load); verify with `ViewServiceTests` (view as roles grants exactly the roles' permissions, never more).
- [x] 2.3 Grep for remaining direct `UserRoles`/`AdministratorId` checks of the current user and route them through `PermissionStore`; verify with service tests.

## 3. Start, end and validation

- [x] 3.1 Add POST endpoints to start and end a view (antiforgery, non-persistent cookie, full page load, return URL checked like sign-in); verify with `ViewEndpointTests` (`SlotterWebFactory`).
- [x] 3.2 Add `ViewService.ValidateAsync` in `OnValidatePrincipal` and in `IdentityRevalidatingAuthenticationStateProvider` (stamps, permissions, deactivation, deleted roles); verify with `ViewServiceTests` and `ViewEndpointTests`.
- [x] 3.3 Record "view started" and "view ended" (with reason) through `IEventRecorder` with resx templates (en, de); verify with `ViewServiceTests`.
- [x] 3.4 Record account activity for the viewer in `AccountActivityMiddleware`; verify with `AccountActivityTests`.

## 4. Account pages

- [x] 4.1 Block `/account/manage/**` and hide calendar feed links in a view; verify with `AccountPageGateMiddlewareTests`.

## 5. UI

- [x] 5.1 Add "View as" to the user menu with role multi-select and user search; verify with bUnit tests.
- [x] 5.2 Add "View as this user" to the user form; verify with bUnit tests.
- [x] 5.3 Add the banner (always visible, "End view"), the view in the user menu and the status messages after an ended view (en, de); verify with bUnit tests.

## 6. Acceptance tests and docs

- [x] 6.1 Bind the steps of the new scenarios (`view-as`, `view-as-ui`, `user-management` account activity) and list them in `covered-scenarios.txt`; run only these scenarios locally.
- [x] 6.2 Document views in `docs/features/roles.md` and `docs/features/users.md`, the event log entries in `docs/get-started/privacy.md`, a decision log entry, and the README / `docs/index.md` / `docs/features/index.md` feature lists; verify with the strict docs build.
- [x] 6.3 Take screenshots (user menu dialog, banner) for the pull request.

## Workflow follow-up

- AI review, the person tries the pull request, archive (`/openspec-archive-change`, spec links in docs to `openspec/specs/`), ready.
