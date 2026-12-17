## Context

`NavMenu.razor` renders daily entries and `AdminNavGroup.razor`, a `MudNavGroup` "Administration" with permission-filtered entries. After sign-in the login page and the external login callbacks redirect to `ReturnUrl` after a local-URL check.

## Decisions

- **Navigation**: `AdminNavGroup` no longer renders a `MudNavGroup`. It renders the heading "Administration" and the same entries as `MudNavLink`s with the same indentation as daily entries, only if at least one entry is visible. Daily entries stay first. Alternative: no heading, only a divider → spec keeps the "Administration" name, which the user-facing docs already use.
- **Return URL**: a helper resolves the local path to its Razor component route (`Router` route table via the app assembly's `RouteAttribute`s) and evaluates its `[Authorize]` policies against the signed-in principal with `IAuthorizationService`. Not permitted or unknown route → `~/`. Runs after the sign-in cookie is issued, with the new principal. Alternative: redirect and let the page show access denied → the problem of #53.
- **AGENTS.md**: the navigation convention names the heading instead of the group.

## Risks / Trade-offs

- [Route matching differs from the router's (constraints, catch-all)] → unknown or unmatched paths keep today's behaviour (redirect to them); only a matched route with a failing policy goes home.
