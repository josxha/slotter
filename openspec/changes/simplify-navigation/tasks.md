## 1. Navigation

- [ ] 1.1 Replace the collapsible group by top-level entries under category headings, move "Blocked times" to the daily entries in `NavMenu.razor`/`AdminNavGroup.razor`; update AGENTS.md navigation convention; verified by updated bindings for the navigation scenarios of role-management-ui, data-cleanup-ui, user-management-ui and the "administration navigation" scenarios of other capabilities
- [ ] 1.2 Update menu descriptions in `docs/features/` and the home page screenshot if the menu is visible

## 2. Return URL

- [ ] 2.1 Helper that checks whether the principal may open a local path, with unit tests (permitted page, forbidden page, unknown path, page without policy)
- [ ] 2.2 Use it in the sign-in redirects (local, LDAP, OIDC); verified by the "Page the user may not open" scenario and the existing return URL scenarios

## 3. Home page

- [ ] 3.1 Hide "Book a resource" for visitors who are not signed in; verified by the "Visitor without book action" scenario

## Workflow follow-up

- Human review, then `openspec archive simplify-navigation` and spec links in `docs/` to `openspec/specs/`.
