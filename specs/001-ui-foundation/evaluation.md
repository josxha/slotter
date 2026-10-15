# 001 – UI foundation: Evaluation

Spec: [spec.md](spec.md)

Evaluated 2026-10-15 against the running app (`dotnet run --project Slotter --launch-profile http`), using HTTP requests and the browser.

| Criterion | Result | Evidence / notes |
|---|---|---|
| AC1 | Pass | `wwwroot/lib/bootstrap` deleted; no `bootstrap`/`btn-*`/`form-*` classes in source or rendered HTML; MudBlazor CSS/JS loaded. |
| AC2 | Pass | Layout (`MudLayout`, app bar, drawer) and all pages incl. Identity use MudBlazor; 12 public pages return 200. |
| AC3 | Pass | Grep finds no uppercase `@page`, `Map*` or `Account/` paths; JS fetch URLs lowercased. |
| AC4 | Pass | `/account/manage` redirects to `/account/login?ReturnUrl=%2Faccount%2Fmanage`; register → confirm email → login → return URL → logout → delete account all work. |
| AC5 | Pass | `Accept-Language: de-AT` → German, `en-US` → English, `fr-FR` → English. |
| AC6 | Pass | Switcher in app bar; interactive page (home) and static page (2FA settings) both switch, keep the current path and set `.AspNetCore.Culture`; the cookie overrides `Accept-Language`. Unsupported culture ignored; external `redirectUri` falls back to `/`. |
| AC7 | Pass | UI text, validation messages ("Dieses Feld ist erforderlich."), Identity errors (password rules) and reconnect dialog appear in German. `MudBlazor.Translations` is registered, but no page uses a MudBlazor component with built-in text yet, so that part is not visible. |
| AC8 | Pass | `<html lang="de">` / `lang="en"` matches the active culture. |
| AC9 | Pass | `dotnet build Slotter.slnx`: 0 errors; only the 6 pre-existing NU1902/NU1903 package vulnerability warnings. |

## Issues found
- Reconnect dialog was still English → localized during evaluation.

## Follow-ups
- Pre-existing NuGet vulnerability warnings: `SQLitePCLRaw.lib.e_sqlite3` 2.1.11 and `System.Security.Cryptography.Pkcs` 9.0.0 (transitive).
- Not checked visually (screenshots unavailable in this session): drawer toggle on static pages and the overall look; worth a manual look.
- Passkey error texts from the browser script are English only.
