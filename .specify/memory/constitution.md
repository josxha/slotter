# Slotter Constitution

## Core Principles

### I. MudBlazor First

- All UI MUST be built with MudBlazor components. Custom components or custom CSS are allowed
  only when MudBlazor has no component that fits, and the reason MUST be stated in the plan.
- Bootstrap and other CSS frameworks MUST NOT be added.
- Pages under `Components/Account` render as static SSR (`[ExcludeFromInteractiveRouting]`);
  their forms MUST use the `MudStatic*` components from `Extensions.MudBlazor.StaticInput`
  and MUST NOT rely on `@onclick` or other interactive event handlers.

Rationale: one component library keeps the UI consistent and avoids maintaining parallel
styling systems.

### II. Lowercase Kebab-Case URLs

- Every URL path MUST be lowercase; multi-word segments MUST use kebab-case
  (e.g. `/account/forgot-password`).
- This applies to `@page` directives, links, redirects, `NavigateTo` targets, minimal API
  endpoints and paths used in JavaScript.
- Query-string parameter names are not affected.

Rationale: predictable, shareable URLs that look the same everywhere.

### III. Localized UI (English and German)

- The UI MUST be available in English (default and fallback) and German.
- User-facing text MUST NOT be hard-coded. Every string MUST exist in both
  `Resources/AppStrings.resx` (English) and `Resources/AppStrings.de.resx` (German) and be
  rendered via `IStringLocalizer<AppStrings>` (injected as `L` in Razor components).
- Validation attributes MUST use `ValidationMessages`; Identity errors go through
  `LocalizedIdentityErrorDescriber`.
- Error status messages MUST start with "Error:" (English) / "Fehler:" (German).
- German text MUST use the formal "Sie".
- The active language is taken from the culture cookie, then the browser's `Accept-Language`
  header, falling back to English.

Rationale: German- and English-speaking users get a complete experience; a single shared
resource keeps translations in one place.

### IV. Schema Changes via EF Core Migrations

- Every database schema change MUST be made through an EF Core migration
  (`dotnet ef migrations add <Name> --project Slotter`) and reviewed before it is applied.
- The database MUST NOT be edited by hand, and `*.db` files MUST NOT be committed.

Rationale: reproducible schema history across machines and environments.

### V. Clean Builds

- `dotnet build Slotter.slnx` MUST pass with no new warnings before a task counts as done.
- Nullable reference types stay enabled; the null-forgiving operator `!` MUST NOT be used
  without a stated reason.

Rationale: warnings hide real defects; a clean baseline keeps new problems visible.

## Technology Stack and Constraints

- .NET 10 Blazor Web App with global Interactive Server rendering; Identity account pages and
  `/error` are static SSR.
- UI: MudBlazor (plus `Extensions.MudBlazor.StaticInput` and `MudBlazor.Translations`).
- Authentication: ASP.NET Core Identity with the Razor account components.
- Data: EF Core with SQLite.
- Secrets MUST NOT be committed; local configuration uses user secrets.
- Non-obvious technical decisions MUST be recorded in `docs/decisions.md`.

## Development Workflow and Quality Gates

- Features follow the Spec Kit flow: `/speckit-specify` → (`/speckit-clarify`) →
  `/speckit-plan` → `/speckit-tasks` → (`/speckit-analyze`) → `/speckit-implement`.
- Every plan MUST pass the Constitution Check against Principles I–V before implementation
  starts; any justified deviation is documented in the plan's Complexity Tracking.
- Before a feature is complete: the build passes without new warnings, every acceptance
  criterion is checked in the running app (`dotnet run --project Slotter`), and new UI text is
  checked in both languages.

## Governance

- This constitution supersedes other development practices in this repository.
- Amendments are made via `/speckit-constitution`, MUST be approved by the project owner and
  MUST update the version below.
- Versioning: MAJOR for removed or redefined principles, MINOR for new principles or sections,
  PATCH for clarifications.
- Plans, task lists and reviews MUST verify compliance with this constitution.

**Version**: 1.0.0 | **Ratified**: 2026-10-15 | **Last Amended**: 2026-10-15
