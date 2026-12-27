## Context

`MainLayout.razor` renders the logo (`BrandingAssets.LogoPath`) and `App:Name` as `MudText` inside the home link of the app bar. `AppOptions` (section `App`) holds the branding settings; `AppOptionsValidator` checks them at startup.

## Goals / Non-Goals

**Goals:**
- Operators can hide the text name next to the logo.

**Non-Goals:**
- Other header layouts (logo size, position, name only).
- Changing the tab title, alt text, emails or authenticator issuer.

## Decisions

- **Boolean `App:ShowNameInHeader`, default `true`.** A positive name avoids a double negative in configuration; the default keeps today's header. Alternative `App:LogoContainsName`: describes the logo instead of the effect and reads oddly for the default logo.
- **Applies with and without `App:Logo`.** Without a configured logo it shows the Slotter logo alone. No startup error: the combination is harmless, and a validation rule would add a failure mode for little gain.
- **Accessible name stays.** While the text is hidden, the home link gets `aria-label` = `App:Name`. The logo's alt text alone is not enough: without `App:Logo` it is "Slotter otter mascot".
- **No trailing space.** The logo's right margin (`mr-2`) separates it from the name and is left out while the name is hidden.

## Risks / Trade-offs

- [Operator turns the name off with a logo that does not contain it] → The tab title and alt text still name the instance; the docs say what the setting is for.
