## 1. Setting and layout

- [ ] 1.1 Add `ShowNameInHeader` (default `true`) to `AppOptions`; `MainLayout.razor` renders the name only when it is `true`. Verify: bUnit `MainLayoutTests` (name shown by default, hidden with `false`, logo alt text unchanged).

## 2. Acceptance tests

- [ ] 2.1 Bind "Name next to the logo" and "Logo without name" (reuse the existing setting and logo steps) and list them in `covered-scenarios.txt`. Verify: run only these scenarios locally.

## 3. Docs

- [ ] 3.1 Add `App:ShowNameInHeader` to section "Instance" of `docs/get-started/configuration.md`. Verify: `zensical build --strict`.
