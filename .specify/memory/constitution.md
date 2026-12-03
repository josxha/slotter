# Slotter Constitution

## Core Principles

### I. English Source, Bilingual Interface

All code, comments, specifications and documentation in this repository MUST be written in
English. Every user-facing string MUST be localized for English (default) and German; a feature
is not complete while a string exists in only one language.

Rationale: Slotter is intended to become open source; its users at the university work in both
languages.

### II. Server-Side Authorization

Every action that reads or changes protected data MUST be authorized on the server, independent
of what the interface shows or hides. Hiding a menu entry or button is a usability measure, not
an access control.

Rationale: Interactive Server rendering keeps state on the server; client-side checks alone can be
bypassed.

### III. Business Rules Are Enforced and Tested in One Place

Domain rules (validation, consistency between entities, deletion constraints) MUST be enforced in
a single domain/service layer, not duplicated in UI components. Each rule MUST be covered by an
automated test, and each acceptance scenario of a specification MUST be verifiable by an
automated or documented manual test.

Rationale: Rules in the legacy system were spread over UI templates and partly not enforced; a
single tested place keeps behavior predictable and maintainable.

### IV. Simplicity and Platform First

Use the platform and libraries already chosen (.NET, ASP.NET Core Identity, EF Core, MudBlazor)
before adding dependencies or custom components. New dependencies and deviations MUST be
justified in `docs/decisions.md`. Build only what a specification requires (YAGNI).

Rationale: The system is maintained by a small team; every extra moving part is a maintenance
risk.

### V. Safe Data Changes

Destructive or far-reaching actions (delete, bulk change) MUST ask for confirmation and MUST NOT
silently remove or orphan dependent data. Schema changes MUST be delivered as EF Core migrations.

Rationale: Staff reported accidental clicks with immediate effect in the legacy system; booking
data is business-critical.

## Technology Constraints

- .NET 10 Blazor Web App, Interactive Server rendering; account pages static SSR.
- Persistence via EF Core (SQLite by default) with migrations.
- UI built with MudBlazor; light theme from `SlotterTheme`.
- Localization through the shared `AppStrings` resources.
- Dates and times are interpreted in one configured system time zone, independent of the UI
  language.

## Development Workflow

- Features are specified (`specs/NNN-name/spec.md`), planned, broken into tasks and then
  implemented; a specification is reviewed by a human before planning starts.
- Every change builds without errors and keeps existing tests green.
- Technical decisions are recorded in `docs/decisions.md`; architecture documentation lives in
  `docs/architecture.md`.

## Governance

This constitution takes precedence over other development guidance in this repository. Amendments
are made by pull request that states the change and its rationale and updates the version:
MAJOR for removed or redefined principles, MINOR for new principles or sections, PATCH for
clarifications. Reviews of specifications, plans and pull requests check compliance with these
principles; deviations MUST be justified in the plan's complexity tracking.

**Version**: 1.0.0 | **Ratified**: 2026-12-03 | **Last Amended**: 2026-12-03
