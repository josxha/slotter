# 001 – UI foundation: Tasks

Design: [design.md](design.md)

Each task is small enough to implement and build in one step. Reference the acceptance criteria it serves.

- [x] T1: Add `MudBlazor`, `Extensions.MudBlazor.StaticInput`, `MudBlazor.Translations`; register services; add MudBlazor CSS/JS and usings. (AC1)
- [x] T2: Switch to global Interactive Server rendering; mark account pages `[ExcludeFromInteractiveRouting]`. (AC2)
- [x] T3: Rebuild `MainLayout` and `NavMenu` with MudBlazor; delete their `.razor.css` files. (AC2)
- [x] T4: Remove `Counter`, `Weather`, `Auth`; convert `Home`, `Error`, `NotFound` to MudBlazor. (AC2)
- [x] T5: Convert Identity shared components (`StatusMessage`, `ManageLayout`, `ManageNavMenu`, `ExternalLoginPicker`, `ShowRecoveryCodes`, `PasskeySubmit`). (AC2)
- [x] T6: Convert Identity pages (login, register, password, confirmation pages). (AC2)
- [x] T7: Convert Identity manage pages. (AC2)
- [x] T8: Remove Bootstrap: `wwwroot/lib/bootstrap/`, Bootstrap rules in `app.css`, leftover Bootstrap classes. (AC1)
- [x] T9: Rename all routes and internal paths to lowercase kebab-case, incl. endpoints and `PasskeySubmit.razor.js`; configure Identity cookie paths and `LowercaseUrls`. (AC3, AC4)
- [x] T10: Add request localization (`en`, `de`), `/culture/set` endpoint, dynamic `<html lang>`. (AC5, AC6, AC8)
- [x] T11: Add `AppStrings.resx` / `AppStrings.de.resx` and `LanguageSwitcher`; localize layout and app pages. (AC6, AC7)
- [x] T12: Localize Identity pages, validation attributes and `LocalizedIdentityErrorDescriber`. (AC7)
- [x] T13: Record decisions 004–007 in `docs/decisions.md`; update `AGENTS.md` rules (MudBlazor first, lowercase kebab-case routes, all UI text via `IStringLocalizer<AppStrings>` in en + de) and the "Add a page" skill in `SKILLS.md`. (AC1–AC8)
- [x] T14: Build with no new warnings; run the app and check login/logout/register flows and both languages. (AC4, AC9)

## Implementation notes
- Template already had `[ExcludeFromInteractiveRouting]` in `Account/Pages/_Imports.razor`; `/error` got it too because it reads `HttpContext`.
- Drawer toggle uses `MudStaticNavDrawerToggle`, which works in both static and interactive mode, so no separate interactive toggle was needed.
- Data annotation messages are field-agnostic ("This field is required.") instead of using `[Display]` names, so field labels only live in the Razor markup.
- `ReconnectModal` texts were localized as well (found during evaluation).
- Passkey errors produced by `PasskeySubmit.razor.js` in the browser stay English; the "Error:" prefix around them is localized.
- No Google Fonts link (privacy); MudBlazor falls back to system fonts.
