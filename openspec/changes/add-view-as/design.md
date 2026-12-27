# Design

## Context

Services and pages identify the acting user by the `NameIdentifier` claim and read roles and permissions by user id (`PermissionStore`, `UserRoleQueries.RoleIdsOfAsync`, direct `UserRoles` checks for `Administrator`). Permission checks are cached per circuit for 5 s (`PermissionCache`). Sessions are cookie-based (ASP.NET Core Identity); the security stamp is checked on requests (`SecurityStampValidator`) and every minute in circuits (`IdentityRevalidatingAuthenticationStateProvider`). Writes go through `ApplicationDbContext` with the `WriteLock` and `DataChangeInterceptor` interceptors.

## Goals / Non-Goals

**Goals:**
- One mechanism for both kinds of view; no code path in services needs to know about views except role resolution.
- A view can never do more than the viewer: no extra permission, no write, no access to credentials of the viewed user.
- Fail closed: if the view cannot be validated, it ends.

**Non-Goals:**
- Acting on behalf of a user (changes in their name). "Book for others" covers that and keeps the real actor.
- Notifying the viewed user.
- Views for API clients or calendar feeds.

## Decisions

### The view lives in the authentication cookie

Starting a view re-issues the Identity cookie through `SignInManager` with a principal for the view; ending it re-issues the viewer's own principal. The view principal carries:

- `slotter:viewer` – viewer id, and `slotter:viewer_stamp` – the viewer's security stamp (actor claim, as `act` in RFC 8693);
- `slotter:view_expires` – UTC expiry (start + 1 h);
- view as user: `NameIdentifier`, name and security stamp of the viewed user, so every service sees that user without changes;
- view as roles: the viewer's own identity plus `slotter:view_roles` (role ids).

The cookie is not persistent, whatever "remember me" was. Start and end are POST endpoints with antiforgery (like log-out), followed by a full page load, because a circuit keeps its authentication state.

Alternative: keep the view in circuit state only (scoped service). Rejected: lost on reload, not available to static account pages and minimal endpoints, and every service would need it passed in.

Alternative: a separate cookie next to the Identity cookie. Rejected: two cookies can get out of step (sign-out clearing one), and the claims are already validated with the Identity cookie.

### Validation on every request and circuit revalidation

A `ViewValidator` runs in the cookie's `OnValidatePrincipal` (every request, not only at the security stamp interval) and in `IdentityRevalidatingAuthenticationStateProvider`. It checks expiry, the viewer's stamp, active state and view permission, the viewed user's active state and the rule "viewer holds every permission of the view" (`RoleRules.CanPassOn`), and that the roles still exist. On failure it re-issues the viewer's principal, or signs out if the viewer is no longer valid, records "view ended" with the reason and sets the status message. In a circuit, failed revalidation forces a reload to the end endpoint.

The check costs a few indexed queries per request; requests in a view are rare.

### Role resolution honours the view

A scoped `CurrentView` (from `HttpContext` or the circuit's `AuthenticationStateProvider`, set per inbound circuit activity with a `CircuitHandler`) exposes the active view. `PermissionStore`, `RoleIdsOfAsync` (becomes a method of a scoped `UserRoles` service) and the administrator checks return the view's roles when the queried user id is the current principal's id and a view as roles is active. Queries about other users stay unchanged. `PermissionCache` entries are keyed by the view as well.

Alternative: give the view principal a synthetic user id. Rejected: bookings, registrations and the user menu would have no owner.

### Read-only enforced in the data layer

A `ViewReadOnlyInterceptor` (save changes and non-query commands) throws `ViewReadOnlyException` when `CurrentView` is active, unless the context is flagged for bookkeeping (event recording, account activity of the viewer). Pages handle it like other rejected actions: the shared status message shows the read-only text. UI elements stay visible so the viewer sees the page as the viewed roles or user would.

Alternative: check in every service. Rejected: easy to miss one; the interceptor fails closed for code added later. Service checks would duplicate it.

Emails are sent only after successful changes, so none is sent. The language selection stores the preference only outside a view.

### Account pages blocked

`AccountPageGateMiddleware` (already gates account pages) returns the "not available in a view" page for `/account/manage/**` and the calendar feed link while a view is active. Personal data download and authenticator setup would otherwise show secrets of the viewed user.

### Account activity

`AccountActivityMiddleware` records the viewer id from `slotter:viewer` instead of `NameIdentifier`.

### Permissions

`ViewAsRoles` and `ViewAsUsers` in category `UsersAndRoles`. Split because a view as user shows personal data, a view as roles does not. Administrators hold both through `Administrator`.

## Risks / Trade-offs

- [A service checks `UserRoles` of the current user directly and misses the view] → grep for `UserRoles` and `AdministratorId`; tests per affected service in a view as roles.
- [A write path bypasses the interceptor (raw SQL, separate connection)] → there is no raw SQL outside migrations and backups; backup restore needs "Restore backups", which no view grants beyond the viewer, and is blocked by the interceptor too.
- [Stolen cookie in a view] → same exposure as the viewer's own cookie; the view expires after an hour and validates the viewer's stamp.
- [Personal data shown to staff] → permission split, eligibility rule, event log entry; listed in the privacy data inventory.
- [Viewer believes a change was saved] → read-only message on every rejected change, banner on every page.

## Migration Plan

No schema change. The new permissions are not granted to existing roles except `Administrator`, which holds every permission. Decision log entry for "views in the authentication cookie, read-only in the data layer".
