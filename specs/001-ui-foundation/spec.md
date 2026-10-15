# 001 – UI foundation: MudBlazor, lowercase URLs, localization

Status: Done

## Problem
The app still uses the default template UI: Bootstrap styling, mixed-case URLs (`/Account/Login`) and English-only text. Before building Slotter features, the UI needs a consistent component library, clean URLs and support for English and German users.

## Goals
- Replace Bootstrap with MudBlazor across the whole app, including the Identity account pages.
- MudBlazor components are the default building blocks; custom components only when MudBlazor has no fitting component.
- All URL paths are lowercase.
- UI is available in English (main language) and German.
- Language is chosen from the browser on first visit, English if the browser language is not supported; users can switch language manually.

## Non-goals
- Languages other than English and German.
- Localized URL paths (e.g. `/de/...` or translated slugs).
- Translating user-generated content or emails (email sending is a no-op today).
- Custom theme/branding beyond basic primary colors and the logo.

## User stories
- As a visitor with a German browser, I see the app in German without doing anything.
- As a visitor with any other browser language, I see the app in English.
- As a user, I can switch between English and German and the choice is remembered.
- As a user, I see clean lowercase URLs that I can share or type.

## Acceptance criteria
- [x] AC1: No Bootstrap files or Bootstrap CSS classes remain in the project; the app is styled with MudBlazor.
- [x] AC2: Layout (app bar, navigation drawer) and all existing pages, including the Identity account pages, use MudBlazor components.
- [x] AC3: Every route template and every internal link, redirect and endpoint path is lowercase (multi-word paths in kebab-case, e.g. `/account/forgot-password`).
- [x] AC4: Login, logout, access-denied redirects and passkey/external-login endpoints work with the new lowercase paths.
- [x] AC5: With `Accept-Language: de-DE` (or `de`, `de-AT`, …) the UI is German; with `en-*` or any unsupported language it is English.
- [x] AC6: A language switcher is visible on every page; switching sets a cookie that overrides the browser language and stays the same page.
- [x] AC7: All user-facing text, including validation and Identity error messages and MudBlazor's own built-in texts, appears in the selected language.
- [x] AC8: `<html lang>` matches the active language.
- [x] AC9: `dotnet build Slotter.slnx` passes with no new warnings.

## Open questions
- Lowercase style: kebab-case for multi-word paths (`/account/forgot-password`) – proposed. Alternative: plain lowercase (`/account/forgotpassword`).
- Template demo pages `Counter`, `Weather` and `Auth`: remove them (proposed) or keep and convert?
