# Slotter – Agent Instructions

Booking system for the Open Innovation Lab (HTWG Konstanz). .NET 10 Blazor Web App (Interactive Server), MudBlazor, EF Core with SQLite, ASP.NET Core Identity with optional LDAP.

## Writing style

Applies to code comments, docs, specs, proposals, designs, tasks and commit messages.

- No flowery language: no filler, no marketing tone, no superlatives, no restating what was already said.
- Stay focused: write only what the reader needs to build, review or test the change. Leave out background that does not affect a decision.
- Short sentences, concrete terms, one statement per bullet.
- English only.

## Conventions

- Technical decisions go to `docs/decisions.md` (append-only log, format defined there).
- Architecture documentation goes to `docs/architecture.md` (arc42).
- Every UI string needs an entry in `Resources/AppStrings.resx` and `Resources/AppStrings.de.resx`.
- URL paths are lowercase kebab-case.
- Spec-driven workflow with OpenSpec: changes live in `openspec/changes/`, specs in `openspec/specs/`.
- Keep this file up to date when rules or conventions change.
