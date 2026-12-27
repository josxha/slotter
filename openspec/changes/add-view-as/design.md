# Design

## Context

Services and pages identify the acting user by the `NameIdentifier` claim and read roles and permissions by user id (`PermissionStore`, `UserRoleQueries.RoleIdsOfAsync`, direct `UserRoles` checks for `Administrator`). Permission checks are cached per circuit for 5 s (`PermissionCache`). Sessions are cookie-based (ASP.NET Core Identity); the security stamp is checked on requests (`SecurityStampValidator`) and every minute in circuits (`IdentityRevalidatingAuthenticationStateProvider`). Writes go through `ApplicationDbContext` with the `WriteLock` and `DataChangeInterceptor` interceptors.

## Goals / Non-Goals

**Goals:**
- One mechanism for both kinds of view; no code path in services needs to know about views except role resolution.
- A view can never do more than the viewer: no extra permission, no access to credentials of the viewed user.
- Fail closed: if the view cannot be validated, it ends.

**Non-Goals:**
- Notifying the viewed user.
- Views for API clients or calendar feeds.

## Decisions

### The view lives in the authentication cookie

Starting a view re-issues the Identity cookie through `SignInManager` with a principal for the view; ending it re-issues the viewer's own principal. The view principal carries:

- `slotter:viewer` – viewer id, and `slotter:viewer_stamp` – the viewer's security stamp (actor claim, as `act` in RFC 8693);
- view as user: `NameIdentifier`, name and security stamp of the viewed user, so every service sees that user without changes;
- view as roles: the viewer's own identity plus `slotter:view_roles` (role ids).

The cookie is not persistent, whatever "remember me" was, so a view also ends when the browser closes. There is no timeout (decided with the maintainer). Start and end are POST endpoints with antiforgery (like log-out), followed by a full page load, because a circuit keeps its authentication state.

Alternative: keep the view in circuit state only (scoped service). Rejected: lost on reload, not available to static account pages and minimal endpoints, and every service would need it passed in.

Alternative: a separate cookie next to the Identity cookie. Rejected: two cookies can get out of step (sign-out clearing one), and the claims are already validated with the Identity cookie.

### Validation on every request and circuit revalidation

`ViewService.ValidateAsync` runs in the cookie's `OnValidatePrincipal` (`ViewEndpoints.ValidatePrincipalAsync`) (every request, not only at the security stamp interval) and in `IdentityRevalidatingAuthenticationStateProvider`. It checks the viewer's stamp, active state and view permission, the viewed user's active state and the rule "viewer holds every permission of the view" (`RoleRules.CanPassOn`), that the viewer could hold each role of the view (member, or "Manage role members" plus `CanPassOn`, as `RoleService.AddMemberAsync`; administrators always), and that the roles still exist. Roles without permissions grant access to resources, option values, events and announcements, so permissions alone are not enough. On failure it re-issues the viewer's principal, or signs out if the viewer is no longer valid, records "view ended" with the reason and sets a short-lived cookie for the message on the next page. In a circuit, failed revalidation and the banner's check on navigation force a full reload, so the cookie check ends the view.

The check costs a few indexed queries per request; requests in a view are rare.

### Role resolution honours the view

A scoped `CurrentView` (from the circuit's `AuthenticationStateProvider`, else `HttpContext`) exposes the active view. `PermissionStore` (now also `RoleIdsOfAsync`) and its administrator checks return the view's roles when the queried user id is the viewer's and a view as roles is active; `HasOwnPermissionAsync` and `IsOwnAdministratorAsync` read the stored roles for the view rules. Queries about other users stay unchanged. `PermissionCache` needs no view key: it lives per request or circuit, and starting or ending a view loads the page anew.

Alternative: give the view principal a synthetic user id. Rejected: bookings, registrations and the user menu would have no owner.

### Actions allowed

Actions run with the view's identity and roles; services need no change. Events of actions in a view are recorded as by the viewed user; only "view started" and "view ended" name the viewer (decided with the maintainer: actions in a view are the viewer's responsibility). Emails go out as for the viewed user.

Alternative: read-only views, enforced by an interceptor that rejects writes. Rejected (decided with the maintainer): more code (interceptor, bookkeeping exemptions, error handling on every page) for little gain, since a view never exceeds the viewer's own permissions and viewing as users is meant for administrators.

### Account pages blocked

`AccountPageGateMiddleware` (already gates account pages) returns the "not available in a view" page for `/account/manage/**` and the calendar feed link while a view is active. Email and password changes, two-factor setup, personal data download and the feed link would otherwise allow a takeover of the viewed account or show its secrets.

### Account activity

`AccountActivityMiddleware` records the viewer id from `slotter:viewer` instead of `NameIdentifier`.

### Permissions

`ViewAsRoles` and `ViewAsUsers` in category `UsersAndRoles`. Split because a view as user shows personal data, a view as roles does not. Administrators hold both through `Administrator`.

## Risks / Trade-offs

- [A service checks `UserRoles` of the current user directly and misses the view] → grep for `UserRoles` and `AdministratorId`; tests per affected service in a view as roles.
- [Changes in the viewed user's name are mistaken for their own] → accepted; "view started" and "view ended" events show when a view was active.
- [Stolen cookie in a view] → same exposure as the viewer's own cookie; the view validates the viewer's stamp.
- [Personal data shown to staff] → permission split, eligibility rule, event log entry; listed in the privacy data inventory.
- [Viewer forgets the view is active] → banner on every page that stays visible, view shown in the user menu; non-persistent cookie.
- [Other open tabs keep the principal of their circuit after a view starts or ends] → accepted; HTTP requests use the new cookie at once, a circuit keeps its principal until it reloads. Both principals stay within the viewer's permissions, and the banner shows which one a tab uses.
- [Requests in a view cost about 6–8 queries for the check] → accepted for a tool used by few people for a short time.
- [Concurrent requests that find a view no longer allowed record "view ended" more than once] → accepted; the entries are identical.

## Migration Plan

No schema change. The new permissions are not granted to existing roles except `Administrator`, which holds every permission. Decision log entry for "views in the authentication cookie".
