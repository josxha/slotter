## 1. Layout

- [x] 1.1 `AppOptions.Name` (default `Slotter`), app bar uses it, `AppPageTitle` component, all pages switched (verified by `AppPageTitleTests` and a grep test that no page uses `<PageTitle>` directly)
- [x] 1.2 `UserMenu` (interactive `MudMenu`, static fallback), account entries removed from `NavMenu` (verified manually with Playwright on wide and narrow viewport, signed in and anonymous, interactive and account pages)
- [x] 1.3 `LanguageSwitcher` as dropdown with static fallback (verified manually with Playwright)

## 2. Forms

- [x] 2.1 Edit pages of resources, groups, options, opening hours, users, blocked times return to their list after saving; new role opens its page (verified manually with Playwright)
- [x] 2.2 Role form groups permissions by `Permissions.Categories` (verified by `PermissionCatalogTests.Every_permission_in_one_category` and manually)

## 3. Rules

- [x] 3.1 Negative prices for adding values, replacing values ≥ 0 (verified by `CatalogRulesTests`)
- [x] 3.2 `PriceCalculator` clamps at 0 (verified by `PriceCalculatorTests`)
- [x] 3.3 Message for a missing required option en/de (verified by `ResourceTests`)

## 4. Docs

- [x] 4.1 `App:Name` in `docs/operations/configuration.md`; options (discount) and roles (categories) in the user guide (verified by `zensical build --strict`)

## Workflow follow-up

- [ ] AI code review, then archive the change and switch doc spec links to `openspec/specs/`.
