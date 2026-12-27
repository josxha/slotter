# Tasks

## 1. Permissions and view model

- [ ] 1.1 Add `ViewAsRoles` and `ViewAsUsers` to `Permissions` (All, category UsersAndRoles) with resx names and descriptions (en, de); verify with `PermissionsTests` and the permission catalog acceptance scenario.
- [ ] 1.2 Add the view claims and a `CurrentView` scoped service (HTTP and circuit via `CircuitHandler`); verify with `CurrentViewTests`.
- [ ] 1.3 Add `ViewService` to check eligibility (permission, no nested view, active account, not self, `CanPassOn`, roles exist, `Signed-in users` not selectable) and build the view principal; verify with `ViewServiceTests`.

## 2. Role resolution

- [ ] 2.1 Move `RoleIdsOfAsync` into a scoped `UserRoles` service that honours a view as roles for the current user; switch all callers; verify with `UserRolesTests` and the tests of resources, option values, event registration and announcements in a view.
- [ ] 2.2 Make `PermissionStore` (permissions, administrator check) and `PermissionCache` honour the view; verify with `PermissionHandlerTests` (view as roles grants exactly the roles' permissions, never more).
- [ ] 2.3 Grep for remaining direct `UserRoles`/`AdministratorId` checks of the current user and route them through `UserRoles`; verify with service tests.

## 3. Start, end and validation

- [ ] 3.1 Add POST endpoints to start and end a view (antiforgery, non-persistent cookie, full page load, return URL checked like sign-in); verify with `ViewEndpointTests` (`SlotterWebFactory`).
- [ ] 3.2 Add `ViewValidator` in `OnValidatePrincipal` and in `IdentityRevalidatingAuthenticationStateProvider` (expiry, stamps, permissions, deactivation, deleted roles); verify with `ViewValidatorTests`.
- [ ] 3.3 Record "view started" and "view ended" (with reason) through `IEventRecorder` with resx templates (en, de); verify with `ViewServiceTests`.
- [ ] 3.4 Record account activity for the viewer in `AccountActivityMiddleware`; verify with `AccountActivityTests`.

## 4. Read-only and account pages

- [ ] 4.1 Add `ViewReadOnlyInterceptor` and the bookkeeping exemption (event log, account activity); verify with `ViewReadOnlyInterceptorTests` (save changes and `ExecuteUpdate` rejected, event recording allowed).
- [ ] 4.2 Show the read-only status message for `ViewReadOnlyException` on pages; do not store the language preference in a view; verify with bUnit tests of the booking page and opening hours page.
- [ ] 4.3 Block `/account/manage/**` and hide calendar feed links in a view; verify with `AccountPageGateMiddlewareTests`.

## 5. UI

- [ ] 5.1 Add "View as" to the user menu with role multi-select and user search; verify with bUnit tests.
- [ ] 5.2 Add "View as this user" to the user form; verify with bUnit tests.
- [ ] 5.3 Add the banner with "End view" and the status messages after an ended view (en, de); verify with bUnit tests.

## 6. Acceptance tests and docs

- [ ] 6.1 Bind the steps of the new scenarios (`view-as`, `view-as-ui`, `user-management` account activity) and list them in `covered-scenarios.txt`; run only these scenarios locally.
- [ ] 6.2 Document views in `docs/features/roles.md` and `docs/features/users.md`, the event log entries in `docs/get-started/privacy.md`, a decision log entry, and the README / `docs/index.md` / `docs/features/index.md` feature lists; verify with the strict docs build.
- [ ] 6.3 Take screenshots (user menu dialog, banner) for the pull request.

## Workflow follow-up

- AI review, the person tries the pull request, archive (`/openspec-archive-change`, spec links in docs to `openspec/specs/`), ready.
