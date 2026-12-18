## Why

Management pages sit in a collapsible "Administration" group, so staff need an extra click for pages they use daily (#43). After sign-in, a user is sent back to the requested page even if they may not open it, and then sees the access denied page (#53).

## What Changes

- The navigation shows all entries on the top level; there are no submenus (#43).
- Entries for daily work come first without a heading: Home, Book, Calendar, Bookings, Events and, new, Blocked times.
- Management entries follow under the headings "Resources" (resources, resource groups, options, opening hours), "Users and roles" (users, roles) and "System" (announcements, event log, data cleanup). The headings match the permission categories on the role page.
- Entries stay filtered by permission; a heading is hidden without any of its entries.
- After sign-in, a return URL to a page the user may not open leads to the home page (#53).

- The home page no longer shows "Book a resource" to visitors who are not signed in; signed-in users see it only with "Book resources" or "Book for others" (unchanged).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `role-management-ui`: "Navigation follows permissions" (collapsible group) is replaced by "Navigation categories".
- `data-cleanup-ui`, `user-management-ui`: "Navigation entry" names the heading; scenarios no longer open a group.
- `blocked-time-management-ui`: "Navigation entry" moves "Blocked times" to the entries for daily work.
- `access-control`: "Return to the requested page after sign-in" leads to the home page if the user may not open the page.
- `home-page`: "Actions on the home page" no longer shows "Book a resource" to visitors.

## Impact

- `NavMenu.razor` (replaces `AdminNavGroup.razor`), home page actions (category headings plus top-level entries), AGENTS.md convention for navigation entries.
- Sign-in redirect (local login, LDAP, OIDC callbacks) checks the target page's authorization.
- Acceptance steps "opens the "Administration" group"; new scenario for the return URL.
- `docs/features/` pages that describe the menu.
