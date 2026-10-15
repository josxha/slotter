# 001 – UI foundation: Design

Spec: [spec.md](spec.md)

## Overview
Three cross-cutting changes on top of the template:
1. MudBlazor replaces Bootstrap. The app switches to global Interactive Server rendering; the Identity account pages stay static SSR (they need `HttpContext` to sign in) and use `Extensions.MudBlazor.StaticInput` for form inputs.
2. All paths become lowercase kebab-case; Identity cookie paths are configured to match.
3. Built-in ASP.NET Core request localization with `en` (default) and `de`, cookie first, then `Accept-Language`.

## Packages
| Package | Version | Purpose |
|---|---|---|
| `MudBlazor` | 9.11.0 | Component library (supports net10.0) |
| `Extensions.MudBlazor.StaticInput` | 4.x | MudBlazor-styled inputs that post in static SSR forms (Identity pages) |
| `MudBlazor.Translations` | 3.6.0 | German texts for MudBlazor's built-in strings (pager, date picker, …) |

## Rendering
- `App.razor`: `<Routes @rendermode="PageRenderMode"/>` and `<HeadOutlet @rendermode="PageRenderMode"/>` with `PageRenderMode = HttpContext.AcceptsInteractiveRouting() ? InteractiveServer : null` (standard .NET template pattern for global interactivity + Identity).
- Account pages get `@attribute [ExcludeFromInteractiveRouting]` via `Components/Account/Pages/_Imports.razor`, so they render static SSR.
- Because the layout is static on account pages, everything in the layout that must work there (navigation, language switcher, logout) uses links or plain form posts, not interactive callbacks. The drawer toggle only works on interactive pages; on account pages the drawer uses its responsive default.

## Components and pages
- `App.razor`: remove Bootstrap link; add MudBlazor CSS/JS (`_content/MudBlazor/MudBlazor.min.css`, `MudBlazor.min.js`), Roboto font; `<html lang="@CultureInfo.CurrentUICulture.TwoLetterISOLanguageName">`.
- `MainLayout.razor`: `MudThemeProvider`, `MudPopoverProvider`, `MudDialogProvider`, `MudSnackbarProvider`, `MudLayout` with `MudAppBar` (title, `LanguageSwitcher`, user/login actions), `MudDrawer` with `NavMenu`, `MudMainContent` + `MudContainer`.
- `NavMenu.razor`: `MudNavMenu` / `MudNavLink`; logout stays a `<form method="post">` with a `MudButton ButtonType="Submit"`.
- New `Components/Layout/LanguageSwitcher.razor`: one `MudButton Href=...` per language (current one highlighted); links point to `/culture/set?culture=de&redirectUri=<current path>`.
- Delete `MainLayout.razor.css`, `NavMenu.razor.css`, Bootstrap rules in `app.css`, and `wwwroot/lib/bootstrap/`. Keep `ReconnectModal` (own CSS, no Bootstrap) and `#blazor-error-ui` styles.
- Identity pages: replace Bootstrap markup with `MudPaper`, `MudGrid`, `MudText`, `MudAlert`, `MudStaticTextField`, `MudStaticCheckBox`, `MudStaticButton`. `StatusMessage` → `MudAlert`. `ManageLayout`/`ManageNavMenu` → `MudGrid` + `MudNavMenu`. Keep the logic unchanged.
- Remove template demo pages `Counter`, `Weather`, `Auth` (pending spec open question); `Home` becomes a localized MudBlazor placeholder.

## URLs
- Rename every `@page` to lowercase kebab-case: `/account/login`, `/account/forgot-password`, `/account/manage/two-factor-authentication`, `/account/manage/rename-passkey/{Id}`, `/error`, …
- Update all hard-coded paths (≈100 occurrences): `href`, `action`, `NavigateTo`, `RedirectTo`, `ToAbsoluteUri`, `MapGroup`/`MapPost` in `IdentityComponentsEndpointRouteBuilderExtensions`, and fetch URLs in `PasskeySubmit.razor.js`.
- `builder.Services.ConfigureApplicationCookie(o => { o.LoginPath = "/account/login"; o.LogoutPath = "/account/logout"; o.AccessDeniedPath = "/account/access-denied"; })` so Identity's own redirects use the new paths.
- `builder.Services.Configure<RouteOptions>(o => o.LowercaseUrls = true)` for any generated links.
- Query-string parameter names (`ReturnUrl`, `code`, …) stay unchanged; Blazor routing stays case-insensitive, so old mixed-case URLs still resolve.

## Localization
- `builder.Services.AddLocalization()`; resources in `Slotter/Resources/`.
- One shared resource: marker class `Slotter.Resources.AppStrings` with `AppStrings.resx` (English, neutral) and `AppStrings.de.resx`. Components inject `IStringLocalizer<AppStrings>` (added to `_Imports.razor`). Keys are short descriptive names (`Nav_Home`, `Login_Title`, …).
- `RequestLocalizationOptions`: supported cultures and UI cultures `en`, `de`; default `en`; providers in order: `CookieRequestCultureProvider`, `AcceptLanguageHeaderRequestCultureProvider` (query-string provider removed). Parent-culture fallback maps `de-DE`, `de-AT`, `de-CH` to `de`. `app.UseRequestLocalization()` before `UseAntiforgery`/endpoint mapping.
- Culture switch endpoint `GET /culture/set?culture=&redirectUri=`: validates culture against the supported list, writes the `.AspNetCore.Culture` cookie (1 year), `LocalRedirect` to `redirectUri` (local URLs only). The full page reload re-creates the circuit with the new culture.
- Validation messages: `[Required]`, `[EmailAddress]`, `[Display]` etc. in Identity input models use `ErrorMessageResourceType`/`ResourceType = typeof(AppStrings)`.
- Identity errors: `LocalizedIdentityErrorDescriber : IdentityErrorDescriber` backed by `AppStrings`, registered with `.AddErrorDescriber<...>()`.
- MudBlazor texts: `builder.Services.AddMudTranslations()`.

## Security
- `redirectUri` on the culture endpoint is restricted to local URLs (`LocalRedirect`) to prevent open redirects.
- Culture cookie is only a preference (not sensitive); values outside the supported list are ignored.
- Authorization of Identity pages is unchanged.

## Alternatives considered
- Per-page interactivity (current setup) – MudBlazor layout features (drawer, popovers) need an interactive layout; global interactivity is the documented MudBlazor/Identity pattern.
- Making Identity pages interactive – not possible for sign-in, which needs `HttpContext` to write cookies.
- Plain HTML inputs styled with MudBlazor classes on Identity pages – fragile and duplicates markup; `StaticInput` is maintained for exactly this case.
- Per-component `.resx` files – more files and duplicated common strings; one shared file is simpler at this size. Can be split later.
- Culture in the URL (`/de/...`) – out of scope; cookie + browser default meets the spec.
- Redirect middleware for mixed-case incoming URLs – unnecessary, routing is case-insensitive.

## Decisions
To be added to `docs/decisions.md` during implementation:
- 004 – MudBlazor as UI library (MudBlazor first, custom components only as fallback)
- 005 – Global Interactive Server rendering, Identity pages static SSR
- 006 – Lowercase kebab-case URL paths
- 007 – Localization: shared resx, cookie + Accept-Language, en default
