## 1. Settings

- [ ] 1.1 Add `Logo`, `Favicon`, `PrimaryColor` to `AppOptions` and `AppOptionsValidator` (readable file, allowed extensions per setting, max 1 MB, `#RRGGBB`, contrast to white ≥ 4.5:1 with the ratio in the message). Verify: `AppOptionsValidatorTests` (each invalid case names the key; nothing set is valid; `#7B1FA2` valid, `#FFD54F` rejected).
- [ ] 1.2 Add the `Branding` singleton (reads files at startup, content type, hash) and the endpoints `GET /branding/logo` and `GET /branding/favicon` (anonymous, cache headers, CSP for SVG, 404 when not configured). Verify: `BrandingEndpointTests` with `SlotterWebFactory` (content and type, cache header, SVG CSP header, 404 without setting).

## 2. Layout, theme and emails

- [ ] 2.1 `MainLayout.razor`: configured logo with versioned URL and alt text "{name} logo", default logo otherwise; resx `Layout_LogoAltCustom` (en, de). `App.razor`: configured favicon, Slotter icon otherwise. Verify: bUnit `MainLayoutTests`; `BrandingEndpointTests` checks the favicon link in the HTML of a static page.
- [ ] 2.2 `SlotterTheme.Create(primaryColor)` and use it in `MainLayout`. Verify: `SlotterThemeTests` (primary replaced, other colours unchanged, default without setting).
- [ ] 2.3 `EmailTemplateRenderer` uses the primary colour from `AppOptions`. Verify: `EmailTemplateRendererTests` (default and configured colour).
- [ ] 2.4 `{ProductName}` returns `App:Name` (new description and example, en/de); add `{Logo}` to `EmailPlaceholders` (common, body only), render it as image with absolute URL and instance name as alt text and in plain text, show it in the editor preview. Verify: `EmailTemplateRendererTests` (`{ProductName}`, logo with and without `App:Logo`, plain text), `EmailTemplateServiceTests` (`{Logo}` in subject rejected).
- [ ] 2.5 `Email:FromName` defaults to `App:Name`. Verify: test of the sender (`SmtpEmailServiceTests` or the class that builds the message).
- [ ] 2.6 Authenticator URI uses `App:Name` as issuer and label prefix. Verify: bUnit or `SlotterWebFactory` test of `/account/manage/enable-authenticator`.
- [ ] 2.7 Home page heading with the instance name; reword the other resx values that name Slotter (en, de). Verify: new `ResourceBrandingTests` (no resx value contains "Slotter" except the default logo alt text); home page bUnit test.

## 3. Acceptance tests

- [ ] 3.1 Bind the new scenarios of `app-layout`, `email-templates`, `email-delivery` and `local-accounts` (settings and temporary image files through the existing setting steps) and list them in `covered-scenarios.txt`; leave the startup scenarios to `AppOptionsValidatorTests` if binding them costs more than they are worth. Verify: run only these scenarios locally.

## 4. Docs

- [ ] 4.1 Add a short "White labelling" paragraph and `App:Logo`, `App:Favicon`, `App:PrimaryColor` to section "Instance" of `docs/get-started/configuration.md` with a Docker mount example and the logo recommendation (PNG for logos used in emails); update the `Email:FromName` default in section "Email"; mention `{Logo}` and the instance name of `{ProductName}` in `docs/features/email-templates.md`. Verify: `zensical build --strict`.
- [ ] 4.2 Add decision "Branding through files read at startup" to `docs/development/decisions.md`. Verify: docs build.
