# Implementation Plan: Branding and passkey removal

**Branch**: `002-branding-passkey-removal` | **Date**: 2026-10-15 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/002-branding-passkey-removal/spec.md`

## Summary

Apply the Slotter color template as a custom MudBlazor `MudTheme`, show a cropped otter logo
(lettering removed) in the app bar, and remove the passkey feature completely: UI, browser script,
endpoints, resources and the `AspNetUserPasskeys` table (Identity schema version 3 → 2 via an EF
Core migration).

## Technical Context

**Language/Version**: C# / .NET 10

**Primary Dependencies**: Blazor Web App, MudBlazor 9.11.0, Extensions.MudBlazor.StaticInput,
ASP.NET Core Identity

**Storage**: SQLite via EF Core (Identity tables)

**Testing**: No test project; validation via build and the running app (see quickstart.md)

**Target Platform**: ASP.NET Core server, modern browsers

**Project Type**: Web application (single Blazor Server project `Slotter/`)

**Performance Goals**: N/A (logo asset kept small, < 50 KB)

**Constraints**: Light theme only; logo must work on the cream app bar and stay sharp on HiDPI

**Scale/Scope**: ~10 files changed, 4 files removed, 1 migration, 1 new image asset

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Check | Status |
|---|---|---|
| I. MudBlazor First | Colors via `MudTheme`/`PaletteLight`; logo via `MudImage`; no custom CSS framework | Pass |
| II. Lowercase kebab-case URLs | No new routes; logo served at `/images/logo.png` | Pass |
| III. Localized UI | Passkey keys removed from both resx files; logo `alt` text localized | Pass |
| IV. EF Core migrations | Passkey table dropped via migration `RemovePasskeys` | Pass |
| V. Clean builds | Build must stay at 0 new warnings | Pass (verified in implementation) |

Post-design re-check: Pass, no violations.

## Project Structure

### Documentation (this feature)

```text
specs/002-branding-passkey-removal/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── routes.md
├── checklists/
│   └── requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
Slotter/
├── Program.cs                                  # Identity SchemaVersion 3 → 2
├── Components/
│   ├── App.razor                               # drop PasskeySubmit.razor.js script
│   ├── Layout/
│   │   ├── MainLayout.razor                    # MudThemeProvider Theme, logo in app bar
│   │   └── SlotterTheme.cs                     # NEW: MudTheme with the color template
│   └── Account/
│       ├── IdentityComponentsEndpointRouteBuilderExtensions.cs  # remove passkey endpoints
│       ├── PasskeyInputModel.cs                # DELETE
│       ├── PasskeyOperation.cs                 # DELETE
│       ├── Pages/Login.razor                   # remove passkey sign-in
│       ├── Pages/Manage/Passkeys.razor         # DELETE
│       ├── Pages/Manage/RenamePasskey.razor    # DELETE
│       └── Shared/
│           ├── ManageNavMenu.razor             # remove Passkeys link
│           ├── PasskeySubmit.razor             # DELETE
│           └── PasskeySubmit.razor.js          # DELETE
├── Data/Migrations/<timestamp>_RemovePasskeys.cs  # NEW
├── Resources/AppStrings(.de).resx              # remove passkey keys, add logo alt text
└── wwwroot/images/logo.png                     # NEW: cropped otter, transparent background
```

**Structure Decision**: Single existing Blazor project `Slotter/`; no new projects.

## Complexity Tracking

No constitution violations.
