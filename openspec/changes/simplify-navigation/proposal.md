## Why

Management pages sit in a collapsible "Administration" group, so staff need an extra click for pages they use daily (#43). After sign-in, a user is sent back to the requested page even if they may not open it, and then sees the access denied page (#53).

## What Changes

- The navigation shows all entries on the top level; there are no submenus. Management pages follow the entries for daily work under the heading "Administration", which only labels this category. Entries stay filtered by permission; the heading is hidden without any of its entries (#43).
- After sign-in, a return URL to a page the user may not open leads to the home page (#53).

Already in place (no change): the home page shows "Book a resource" only to holders of "Book resources" or "Book for others" (home-page, "Actions on the home page").

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `role-management-ui`: "Navigation follows permissions" (collapsible group) is replaced by "Administration heading".
- `data-cleanup-ui`, `user-management-ui`: "Navigation entry" refers to the heading; scenarios no longer open a group.
- `access-control`: "Return to the requested page after sign-in" leads to the home page if the user may not open the page.

## Impact

- `NavMenu.razor`, `AdminNavGroup.razor` (heading plus top-level entries), AGENTS.md convention for navigation entries.
- Sign-in redirect (local login, LDAP, OIDC callbacks) checks the target page's authorization.
- Acceptance steps "opens the "Administration" group"; new scenario for the return URL.
- `docs/features/` pages that describe the menu.
