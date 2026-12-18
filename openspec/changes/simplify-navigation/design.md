## Context

`NavMenu.razor` renders daily entries and `AdminNavGroup.razor`, a `MudNavGroup` "Administration" with permission-filtered entries. After sign-in the login page and the external login callbacks redirect to `ReturnUrl` after a local-URL check.

## Decisions

- **Navigation**: `AdminNavGroup` no longer renders a `MudNavGroup`. Its entries carry a category; it renders per category a heading and the visible entries as `MudNavLink`s with the same indentation as daily entries, and skips categories without visible entries. "Blocked times" moves to `NavMenu.razor` after "Events": staff block machines during daily work. Headings reuse the permission category names and resx keys (`PermissionCategory_*`), so one name per category. Alternative: one heading "Administration" → long flat list without orientation.
- **Return URL**: a helper resolves the local path to its Razor component route (`Router` route table via the app assembly's `RouteAttribute`s) and evaluates its `[Authorize]` policies against the signed-in principal with `IAuthorizationService`. Not permitted → `~/`; a path that matches no page (e.g. an endpoint) keeps today's redirect. Runs after the sign-in cookie is issued, with the new principal. Alternative: redirect and let the page show access denied → the problem of #53.
- **AGENTS.md**: the navigation convention names the category headings instead of the group; docs paths change from "Administration → X" to "<Category> → X".

## Risks / Trade-offs

- [Route matching differs from the router's (constraints, catch-all)] → unknown or unmatched paths keep today's behaviour (redirect to them); only a matched route with a failing policy goes home.
