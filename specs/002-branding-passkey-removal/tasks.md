---

description: "Task list for branding and passkey removal"
---

# Tasks: Branding and passkey removal

**Input**: Design documents from `/specs/002-branding-passkey-removal/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/

**Tests**: Not requested; validation follows quickstart.md.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1, US2)

## Phase 1: Setup

No setup needed (existing project).

## Phase 2: Foundational

No shared prerequisites; the two stories are independent.

---

## Phase 3: User Story 1 - Recognizable Slotter look (Priority: P1) 🎯 MVP

**Goal**: Color template applied app-wide and otter logo in the header.

**Independent Test**: quickstart.md rows "Header", "Page colors", "Success alert".

- [x] T001 [P] [US1] Create cropped, transparent otter logo `Slotter/wwwroot/images/logo.png` from `docs/images/logo_with_name.png`
- [x] T002 [P] [US1] Create `Slotter/Components/Layout/SlotterTheme.cs` with the `MudTheme` palette from research.md
- [x] T003 [US1] Use `SlotterTheme` in `MudThemeProvider` and add the logo (`MudImage`, localized alt text) to the app bar in `Slotter/Components/Layout/MainLayout.razor`
- [x] T004 [US1] Add `Layout_LogoAlt` to `Slotter/Resources/AppStrings.resx` and `AppStrings.de.resx`

**Checkpoint**: Header and colors match the template.

---

## Phase 4: User Story 2 - No passkeys (Priority: P2)

**Goal**: Passkey feature fully removed.

**Independent Test**: quickstart.md rows for `/account/login`, manage navigation, removed routes.

- [x] T005 [US2] Remove passkey sign-in and passkey input model usage from `Slotter/Components/Account/Pages/Login.razor`
- [x] T006 [P] [US2] Delete `Pages/Manage/Passkeys.razor`, `Pages/Manage/RenamePasskey.razor`, `Shared/PasskeySubmit.razor(.js)`, `PasskeyInputModel.cs`, `PasskeyOperation.cs` under `Slotter/Components/Account/`
- [x] T007 [P] [US2] Remove the Passkeys link from `Slotter/Components/Account/Shared/ManageNavMenu.razor`
- [x] T008 [P] [US2] Remove passkey endpoints from `Slotter/Components/Account/IdentityComponentsEndpointRouteBuilderExtensions.cs`
- [x] T009 [P] [US2] Remove the `PasskeySubmit.razor.js` script tag from `Slotter/Components/App.razor`
- [x] T010 [US2] Remove passkey keys (`Login_WithPasskey`, `Common_Or`, `ManageNav_Passkeys`, `Passkeys_*`, `RenamePasskey_*`, `Field_PasskeyName`) from both resx files
- [x] T011 [US2] Set `IdentitySchemaVersions.Version2` in `Slotter/Program.cs` and add migration `RemovePasskeys` in `Slotter/Data/Migrations/`; verified on a fresh database; local `app.db` recreated from migrations (see Notes)

**Checkpoint**: No passkey UI or endpoints; password login works.

---

## Phase 5: Polish & Cross-Cutting Concerns

- [x] T012 Record the theme and passkey decisions in `docs/decisions.md`
- [x] T013 Build with no new warnings and run quickstart.md validation

## Dependencies & Execution Order

- US1 and US2 are independent.
- T003 depends on T001 and T002; T010 after T005–T009; T011 after T006/T008 (no code may reference passkey types).
- T013 runs last.

## Notes

- The old local `Slotter/Data/app.db` recorded the initial migration as `20250709153422_CreateIdentitySchema`
  (from the project template) instead of `00000000000000_CreateIdentitySchema`, so it could not be
  migrated. With the owner's approval it was dropped and recreated from the migrations (accounts lost).
