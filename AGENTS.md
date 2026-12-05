# Slotter – Agent Instructions

Open source booking system for shared resources such as machines and rooms. .NET 10 Blazor Web App (Interactive Server), MudBlazor, EF Core with SQLite, ASP.NET Core Identity with optional LDAP and OpenID Connect.

## Writing style

Applies to code comments, docs, specs, proposals, designs, tasks and commit messages.

- No flowery language: no filler, no marketing tone, no superlatives, no restating what was already said.
- Stay focused: write only what the reader needs to build, review or test the change. Leave out background that does not affect a decision.
- Short sentences, concrete terms, one statement per bullet.
- English only.

## Project rules

- Conventional Commits for commit messages and pull request titles, e.g. `feat: add resource management`, `fix(roles): ...`, `docs: ...`.
- Cover behavior with unit or integration tests in `Slotter.Tests`; use manual or UI checks only for what tests cannot reach.
- Store each piece of information once. Behavior belongs in OpenSpec specs, technical decisions in the decision log. Other documents link there instead of repeating it.
- Every pull request updates the documentation in `docs/` where it changes what users, operators or contributors see or do (user guide, operations, development).
- Pull requests stay in draft until an AI code review is done and the OpenSpec change is complete (tasks checked, specs validated, change archived). Then mark them ready for human review and merge.
- OpenSpec steps use the `openspec` CLI. If it cannot run in the current environment, do these steps in a local checkout instead of editing the generated files by hand.

## Documentation

- Site built with Zensical from `docs/` and `zensical.toml`, deployed to GitHub Pages by `.github/workflows/docs.yml`. Pull requests build it in strict mode.
- `docs/user-guide/`: how to work with Slotter in the browser, one page per feature. Link the feature's spec for exact rules.
- Spec links point to `openspec/changes/<change>/specs/` until the change is archived. Archiving a change includes updating these links to `openspec/specs/`.
- `docs/operations/`: installation, update, configuration. One table per configuration section.
- `docs/development/`: architecture (`architecture.md`, arc42), decision log (`decisions.md`, append-only, format defined there), contribution workflow.
- Adding pages and local preview: see `docs/development/index.md`.
- `README.md`: overview, feature list, quick start. Update the feature list when a feature is added; link to the docs site for details.

## Conventions

- Public repository: no deployment-specific details (organization names, host names, internal processes) and no IDs from external analyses or use case numbers in docs, specs, PR titles or commit messages. Use `example.org` in examples.
- Every UI string needs an entry in `Resources/AppStrings.resx` and `Resources/AppStrings.de.resx`. Exception: labels of user attributes come from configuration (`Users:Attributes`).
- URL paths are lowercase kebab-case.
- Access control: pages use `[Authorize(Policy = Permissions.X)]` with constants from `Slotter/Authorization/Permissions.cs`; never check role names in pages. A new permission goes into `Permissions.All` with resx keys `Permission_<Name>` and `Permission_<Name>_Description`. Management pages get an entry in `Components/Layout/AdminNavGroup.razor`.
- Business events (changes by users, sign-ins, errors users need to see) are recorded through `IEventRecorder` after the operation succeeded, with a type constant in `EventLog/EventTypes.cs` and a resx template `Event_<Category>_<Type>` (en, de). Other diagnostics use `ILogger`.
- Email goes only through `IEmailService` (`Slotter/Email`), account emails through `IAccountEmailSender`/`IEmailSender<ApplicationUser>`. Each email type has a constant in `EmailTypes` and resx keys `Email_<Type>_Subject`, `Email_<Type>_Body`, `Email_<Type>_Action` (en, de). Pass links unencoded; the renderer encodes. Links are rebased on the instance URL `App:PublicUrl` (`AppOptions`); never build mail links from the request host alone. A failed send returns false and is already recorded; do not fail the operation because of it.
- Accounts with `ApplicationUser.HasExternalProfile` (LDAP, OIDC) get name, email and password from the directory or provider. Pages and services must not let users or administrators change these fields or set a password for them.
- Features that own per-user data register an `IUserDeletionParticipant` (`Slotter/Users`) that deletes or keeps the data when an account is deleted.
- Domain rules (e.g. `Slotter/OpeningHours`) stay free of EF Core and UI code so they can be unit-tested.
- Interactive components use `IDbContextFactory<ApplicationDbContext>` (one context per operation), not a long-lived context.
- Tests live in `Slotter.Tests` (xUnit); database tests use SQLite in-memory with migrations applied. Run `dotnet test` before committing.
- Schema changes need an EF Core migration (`dotnet ef migrations add <Name>` in `Slotter/`).
- Migrations must not make EF rebuild a SQLite table (warnings `NonTransactionalMigrationOperationWarning`, `TableRebuildPendingWarning`). On existing tables, `DropColumn`, `AddForeignKey`, `DropForeignKey`, `AlterColumn`, `Add/DropPrimaryKey`, `Add/DropUniqueConstraint` and `AddCheckConstraint` rebuild. Use native `ALTER TABLE ... DROP COLUMN` or `ADD COLUMN ... REFERENCES` in `migrationBuilder.Sql` instead. Native `DROP COLUMN` fails if the column is in an index, PK, UNIQUE or FK constraint, view, trigger or CHECK: drop the index first, otherwise put the rebuild into a migration of its own (decision 015). `MigrationSafetyTests` checks for the warnings and compares the migrated schema with the model.
- Spec-driven workflow with OpenSpec: changes live in `openspec/changes/`, specs in `openspec/specs/` (current behavior). Write MODIFIED and REMOVED deltas against `openspec/specs/`; if a change builds on another open change, merge that one first. CI runs `openspec validate --all --strict` and `dotnet test`.
- `.claude/skills/` holds copies of `.agents/skills/`, not symlinks (symlinks break on Windows without `core.symlinks`). After `openspec update`, replace any new symlinks with copies.
- Keep this file up to date when rules or conventions change.
