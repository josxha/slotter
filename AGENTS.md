# Slotter – Agent Instructions

Open source booking system for shared resources such as machines and rooms. .NET 10 Blazor Web App (Interactive Server), MudBlazor, EF Core with SQLite, ASP.NET Core Identity with optional LDAP.

## Writing style

Applies to code comments, docs, specs, proposals, designs, tasks and commit messages.

- No flowery language: no filler, no marketing tone, no superlatives, no restating what was already said.
- Stay focused: write only what the reader needs to build, review or test the change. Leave out background that does not affect a decision.
- Short sentences, concrete terms, one statement per bullet.
- English only.

## Conventions

- Public repository: no deployment-specific details (organization names, host names, internal processes) and no IDs from external analyses or use case numbers in docs, specs, PR titles or commit messages. Use `example.org` in examples.
- Technical decisions go to `docs/decisions.md` (append-only log, format defined there).
- Architecture documentation goes to `docs/architecture.md` (arc42).
- Every UI string needs an entry in `Resources/AppStrings.resx` and `Resources/AppStrings.de.resx`.
- URL paths are lowercase kebab-case.
- Access control: pages use `[Authorize(Policy = Permissions.X)]` with constants from `Slotter/Authorization/Permissions.cs`; never check role names in pages. A new permission goes into `Permissions.All` with resx keys `Permission_<Name>` and `Permission_<Name>_Description`. Management pages get an entry in `Components/Layout/AdminNavGroup.razor`.
- Business events (changes by users, sign-ins, errors users need to see) are recorded through `IEventRecorder` after the operation succeeded, with a type constant in `EventLog/EventTypes.cs` and a resx template `Event_<Category>_<Type>` (en, de). Other diagnostics use `ILogger`.
- Email goes only through `IEmailService` (`Slotter/Email`), account emails through `IAccountEmailSender`/`IEmailSender<ApplicationUser>`. Each email type has a constant in `EmailTypes` and resx keys `Email_<Type>_Subject`, `Email_<Type>_Body`, `Email_<Type>_Action` (en, de). Pass links unencoded; the renderer encodes. Links are rebased on the instance URL `App:PublicUrl` (`AppOptions`); never build mail links from the request host alone. A failed send returns false and is already recorded; do not fail the operation because of it.
- Features that own per-user data register an `IUserDeletionParticipant` (`Slotter/Users`) that deletes or keeps the data when an account is deleted.
- Domain rules (e.g. `Slotter/OpeningHours`) stay free of EF Core and UI code so they can be unit-tested.
- Interactive components use `IDbContextFactory<ApplicationDbContext>` (one context per operation), not a long-lived context.
- Tests live in `Slotter.Tests` (xUnit); database tests use SQLite in-memory with migrations applied. Run `dotnet test` before committing.
- Schema changes need an EF Core migration (`dotnet ef migrations add <Name>` in `Slotter/`).
- Spec-driven workflow with OpenSpec: changes live in `openspec/changes/`, specs in `openspec/specs/`.
- `.claude/skills/` holds copies of `.agents/skills/`, not symlinks (symlinks break on Windows without `core.symlinks`). After `openspec update`, replace any new symlinks with copies.
- Keep this file up to date when rules or conventions change.
