## 1. Setting and layout

- [x] 1.1 Add `ShowNameInHeader` (default `true`) to `AppOptions`; `MainLayout.razor` renders the name only when it is `true`; otherwise the home link gets `aria-label` = `App:Name` and the logo no right margin. Verify: the acceptance scenarios of 2.1 (the layout has no bUnit test; the header is checked in the browser).

## 2. Acceptance tests

- [x] 2.1 Bind "Name next to the logo", "Logo without name" and "Slotter logo without name" (reuse the existing setting and logo steps) and list them in `covered-scenarios.txt`. Verify: run only these scenarios locally.

## 3. Docs

- [x] 3.1 Add `App:ShowNameInHeader` to section "Instance" of `docs/get-started/configuration.md`. Verify: `zensical build --strict`.
