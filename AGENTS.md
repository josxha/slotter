# AGENTS.md

Slotter is a .NET 10 Blazor Web App (global Interactive Server render mode) with MudBlazor, ASP.NET Core Identity and EF Core on SQLite. UI languages: English (default) and German.

## Layout
- `Slotter/` – the only project. `Components/Pages` (routable pages), `Components/Layout`, `Components/Account` (Identity UI, static SSR), `Data/` (DbContext, entities, migrations), `Resources/` (`AppStrings.resx` + `AppStrings.de.resx`), `Localization/` (culture setup).
- `specs/` – feature specs; see the workflow below.
- `docs/decisions.md` – technical decision log.
- `SKILLS.md` – step-by-step procedures for recurring tasks. Read it before doing one of the tasks it lists.

## Commands
```bash
dotnet build Slotter.slnx
dotnet run --project Slotter
dotnet ef migrations add <Name> --project Slotter
dotnet ef database update --project Slotter
```
There is no test project yet.

## Workflow (spec-driven)
Every feature goes through `specs -> design -> tasks -> implementation -> evaluation` in `specs/NNN-feature-name/`. Do not write code for a feature without an approved `spec.md`, `design.md` and `tasks.md`. Details in [specs/README.md](specs/README.md).

## Rules
- The build must pass with no new warnings before a task counts as done.
- Nullable reference types are enabled; do not suppress them with `!` without a reason.
- Schema changes go through EF Core migrations, never by editing the database.
- Never commit secrets or `*.db` files; use user secrets for local config.
- Record any non-obvious technical choice in `docs/decisions.md`.

## UI rules
- Use MudBlazor components first; write custom components or CSS only when MudBlazor has nothing that fits. No Bootstrap.
- Pages under `Components/Account` are static SSR (`[ExcludeFromInteractiveRouting]`): use `MudStatic*` inputs/buttons from `Extensions.MudBlazor.StaticInput` in their forms, no `@onclick` handlers.
- URL paths are lowercase kebab-case (`/account/forgot-password`) – in `@page`, links, redirects and endpoints.
- No hard-coded user-facing text: add every string to both `AppStrings.resx` and `AppStrings.de.resx` and use the injected `L["Key"]`. Validation attributes use `ValidationMessages`. Error status messages start with "Error:" / "Fehler:". German uses the formal "Sie".
