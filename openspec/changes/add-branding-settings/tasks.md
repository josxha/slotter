## 1. Settings

- [ ] 1.1 Add `Logo`, `Favicon`, `PrimaryColor` to `AppOptions` and `AppOptionsValidator` (readable file, allowed extensions per setting, max 1 MB, `#RRGGBB`, contrast to white ≥ 4.5:1 with the ratio in the message). Verify: `AppOptionsValidatorTests` (each invalid case names the key; nothing set is valid; `#7B1FA2` valid, `#FFD54F` rejected).
- [ ] 1.2 Add the `Branding` singleton (reads files at startup, content type, hash) and the endpoints `GET /branding/logo` and `GET /branding/favicon` (anonymous, cache headers, CSP for SVG, 404 when not configured). Verify: `BrandingEndpointTests` with `SlotterWebFactory` (content and type, cache header, SVG CSP header, 404 without setting).

## 2. Layout, theme and emails

- [ ] 2.1 `MainLayout.razor`: configured logo with versioned URL and alt text "{name} logo", default logo otherwise; resx `Layout_LogoAltCustom` (en, de). `App.razor`: configured favicon, Slotter icon otherwise. Verify: bUnit `MainLayoutTests`; `BrandingEndpointTests` checks the favicon link in the HTML of a static page.
- [ ] 2.2 `SlotterTheme.Create(primaryColor)` and use it in `MainLayout`. Verify: `SlotterThemeTests` (primary replaced, other colours unchanged, default without setting).
- [ ] 2.3 `EmailTemplateRenderer` uses the primary colour from `AppOptions`. Verify: `EmailTemplateRendererTests` (default and configured colour).

- [ ] 2.4 Add `{InstanceName}` and `{Logo}` to `EmailPlaceholders` (common, `{Logo}` body only, localized descriptions en/de), render `{Logo}` as image with absolute URL and instance name as alt text and in plain text, show it in the editor preview. Verify: `EmailTemplateRendererTests` (both placeholders, logo with and without `App:Logo`, plain text), `EmailTemplateServiceTests` (`{Logo}` in subject rejected).

## 3. Acceptance tests

- [ ] 3.1 Bind the new `app-layout` and `email-templates` scenarios (settings and temporary image files through the existing setting steps) and list them in `covered-scenarios.txt`; leave the startup scenarios to `AppOptionsValidatorTests` if binding them costs more than they are worth. Verify: run only these scenarios locally.

## 4. Docs

- [ ] 4.1 Add `App:Logo`, `App:Favicon`, `App:PrimaryColor` to section "Instance" of `docs/get-started/configuration.md` with a Docker mount example and the logo recommendation (PNG for logos used in emails); mention both placeholders in `docs/features/email-templates.md`. Verify: `zensical build --strict`.
- [ ] 4.2 Add decision "Branding through files read at startup" to `docs/development/decisions.md`. Verify: docs build.
