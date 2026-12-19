# Slotter – Agent Instructions

Open source booking system for shared resources such as machines and rooms. .NET 11 Blazor Web App (Interactive Server), MudBlazor, EF Core with PostgreSQL, ASP.NET Core Identity with optional LDAP and OpenID Connect.

## Writing style

Applies to code comments, docs, specs, proposals, designs, tasks and commit messages.

- No flowery language: no filler, no marketing tone, no superlatives, no restating what was already said.
- Stay focused: write only what the reader needs to build, review or test the change. Leave out background that does not affect a decision.
- Short sentences, concrete terms, one statement per bullet.
- English only.

## Project rules

- Conventional Commits for commit messages and pull request titles, e.g. `feat: add resource management`, `fix(roles): ...`, `docs: ...`.
- Cover behavior with unit or integration tests in `Slotter.Tests`; use manual or UI checks only for what tests cannot reach.
- Acceptance tests are generated from the spec scenarios, open changes included, at build time. A spec change that rewords a step of a scenario in `Slotter.AcceptanceTests/covered-scenarios.txt` updates the step bindings in `Slotter.AcceptanceTests/Steps` (see [Acceptance tests](CONTRIBUTING.md#acceptance-tests)). Reuse the wording of existing steps in new scenarios.
- Every pull request that adds or changes scenarios adds their acceptance tests: it binds the steps and lists the scenarios in `covered-scenarios.txt`.
- Store each piece of information once. Behavior belongs in OpenSpec specs, technical decisions in the decision log. Other documents link there instead of repeating it.
- Every pull request updates the documentation in `docs/` where it changes what users, operators or contributors see or do (features, self-hosting, contributing). Feature pages describe and showcase features; they stay general and do not explain every fix, rule or visual detail such as line styles or colours (rules are in the specs).
- A pull request that changes the UI shows screenshots in its description (see [change workflow](CONTRIBUTING.md#change-workflow), step 4): before and after if the change is subtle, generic demo data, 1× scale, cropped to the changed area.
  - Agents cannot upload images through GitHub's API. They commit screenshots to an orphan branch `pr-screenshots`, one folder per pull request (`<number>/<name>.png`, new file name when an image changes), and embed them by raw URL with the commit SHA (`https://raw.githubusercontent.com/<owner>/<repo>/<sha>/<number>/<name>.png`). Never commit them to the feature branch and do not create a branch per pull request. See decision 047.
    - With write access to this repository: use its `pr-screenshots` branch (`<owner>/<repo>` = `josxha/slotter`). Fetch the branch before adding files; if the push is rejected, rebase onto `origin/pr-screenshots` and push again. Use the SHA of the pushed commit in the URL. Never force-push the branch.
    - Without write access (working from a fork): use or create the orphan branch `pr-screenshots` in the fork (a public repository, as every fork of this one) and embed the fork's raw URL (`<owner>/<repo>` = the fork). If the contributor does not want the branch in their fork, ask them to drag the images into the description instead. Screenshots for `docs/` or the README must come from this repository's `pr-screenshots` branch, never from a fork: before merging a fork's pull request, a maintainer copies them to `docs/` on this repository's branch and updates the URLs.
- Follow the [change workflow](CONTRIBUTING.md#change-workflow).
- Draft means steps are missing: mark a pull request ready only when review and merge are left. For a spec change that is after human approval and archiving, so the review can still change the spec deltas.
- OpenSpec steps use the `openspec` CLI. If it cannot run in the current environment, do these steps in a local checkout instead of editing the generated files by hand.

## Guiding contributors

Contributors may have little software development experience. The agent leads them through the change workflow.

- Ask for the goal in plain words. Restate it in one sentence before starting.
- Classify the change as spec change or not (see [Spec change or not](CONTRIBUTING.md#spec-change-or-not)) and say why in one sentence.
- Before each step, say what it does and why, in one or two sentences. Explain unavoidable terms (branch, pull request, spec delta) on first use.
- Run commands for the contributor. Check prerequisites first (see [Tools](CONTRIBUTING.md#tools)) and link install guides instead of explaining them.
- Ask before steps others can see or that are hard to undo: push, opening or merging a pull request, archiving a change, deleting data.
- At the end, say what was done and what the contributor or reviewer does next.

## Documentation

- Site built with Zensical from `docs/` and `zensical.toml`, deployed to GitHub Pages by `.github/workflows/docs.yml`. Pull requests build it in strict mode. Its readers are people who want to know what Slotter does, operators who host it, and contributors. Instructions for agents and developers go into `CONTRIBUTING.md` or this file, not the site.
- `docs/features/`: what users can do with each feature, one page per feature, generic examples, with screenshots. No URL paths, code names, configuration internals or rule details; link the feature's spec for exact rules. `index.md` gives the overview.
- Spec links point to `openspec/changes/<change>/specs/` until the change is archived. Archiving a change includes updating these links to `openspec/specs/`.
- `docs/get-started/` (nav "Self-hosting"): trying Slotter, installation, update, configuration, email, backups. One table per configuration section.
- `docs/development/` (nav "Contributing"): `index.md` holds only what a person does (report, choose cloud or local agent, review, try a pull request, set up the computer with Windows, macOS and Linux tabs); architecture (`architecture.md`, arc42) and decision log (`decisions.md`, append-only, format defined there).
- `CONTRIBUTING.md`: entry point that directs people to the site and agents to this file; tools, build and test, acceptance tests, change workflow, local services, documentation preview.
- Screenshots are not stored on `main`. The site and the README embed them from the `pr-screenshots` branch by raw URL with the commit SHA: screenshots of pull requests from their folder, others from its `docs/` folder (generic demo data, full pages 1280 px wide at 2× scale). Replace a screenshot when its page changes visibly: add a file with a new name and update the URL.
- `docs/index.md`: home page with feature cards and screenshots.
- `README.md`: overview, feature list, quick start. When a feature is added, update the README feature list, the cards on `docs/index.md` and the table in `docs/features/index.md`; each keeps one sentence per feature and links to the feature page for details.

## Conventions

- Public repository: no deployment-specific details (organization names, host names, internal processes) and no IDs from external analyses or use case numbers in docs, specs, PR titles or commit messages. Use `example.org` in examples.
- Every UI string needs an entry in `Resources/AppStrings.resx` and `Resources/AppStrings.de.resx`. Exception: labels of user attributes come from configuration (`Users:Attributes`).
- URL paths are lowercase kebab-case.
- Access control: pages use `[Authorize(Policy = Permissions.X)]` with constants from `Slotter/Authorization/Permissions.cs`; never check role names in pages. A new permission goes into `Permissions.All` with resx keys `Permission_<Name>` and `Permission_<Name>_Description`. Navigation has no submenus. Each page gets an entry with its permission in `Components/Layout/NavMenu.razor`: pages for daily work (e.g. events, blocks) among the daily entries, management pages under the heading of their permission category (`Permissions.Categories`, resx `PermissionCategory_<Key>`).
- Business events (changes by users, sign-ins, errors users need to see) are recorded through `IEventRecorder` after the operation succeeded, with a type constant in `EventLog/EventTypes.cs` and a resx template `Event_<Category>_<Type>` (en, de). Other diagnostics use `ILogger`.
- Email goes only through `IEmailService` (`Slotter/Email`), account emails through `IAccountEmailSender`/`IEmailSender<ApplicationUser>`. Each email type has a constant in `EmailTypes` and resx keys `Email_<Type>_Subject`, `Email_<Type>_Body`, `Email_<Type>_Action` (en, de). Pass links unencoded; the renderer encodes. Links are rebased on the instance URL `App:PublicUrl` (`AppOptions`); never build mail links from the request host alone. A failed send returns false and is already recorded; do not fail the operation because of it.
- Accounts with `ApplicationUser.HasExternalProfile` (LDAP, OIDC) get name, email and password from the directory or provider. Pages and services must not let users or administrators change these fields or set a password for them.
- Features that own per-user data register an `IUserDeletionParticipant` (`Slotter/Users`) that deletes or keeps the data when an account is deleted.
- Domain rules (e.g. `Slotter/OpeningHours`) stay free of EF Core and UI code so they can be unit-tested.
- Interactive components use `IDbContextFactory<ApplicationDbContext>` (one context per operation), not a long-lived context.
- Acceptance tests live in `Slotter.AcceptanceTests` (Reqnroll, Playwright): features are generated from `openspec/specs/` and open changes into `obj/` (no hand-written feature files); `covered-scenarios.txt` lists the covered scenarios, others are skipped; steps arrange data through services; steps of UI capabilities (`*-ui`, `app-layout`, `booking-calendar`, `home-page`) act and check only through the browser, steps of the other capabilities through the app's services (in `Steps/Service/`); open pages with `SlotterDriver.GotoAsync`, which waits until interactive components are connected. Account pages are posted over HTTP with `AccountClient`. Replace only systems outside Slotter (clock, email, OIDC provider, LDAP through `ILdapDirectory`), never Slotter's own services; a new external system gets an interface with a fake, and code that only talks to the real system is `[ExcludeFromCodeCoverage]`; use that attribute for nothing else. Leave a scenario unbound only when its test costs much more than the behavior is worth.
- Coverage goal: at least 85 % of the lines. Codecov fails a pull request that lowers project coverage (`codecov/project`), brings it below 85 % (`codecov/project/minimum`) or covers less than 90 % of the lines it changes (`codecov/patch`); see `codecov.yml`.
- Tests live in `Slotter.Tests` (xUnit); database tests get their own PostgreSQL database cloned from a migrated template (`TestDatabase`, Testcontainers or `SLOTTER_TEST_POSTGRES`). Before committing, run the test classes a change touches: those you changed and those of the changed code (`<Type>Tests`), e.g. `dotnet test Slotter.Tests --filter "FullyQualifiedName~<Class>"` (substring match, `~Bookings.` runs a folder). Changes to migrations, the model, `Program.cs`/DI, `WriteLock` or test infrastructure (`TestDatabase`, `PageTestContext`, `SlotterWebFactory`) run `dotnet test Slotter.Tests` in full. Page components are tested with bUnit (`PageTestContext`: the app's services, a fixed clock, helpers that fill, select and click by label); static account pages are posted over HTTP with `SlotterWebFactory`.
- Locally, run only the acceptance scenarios a change adds or changes, and the runs that take screenshots for the pull request (see [Acceptance tests](CONTRIBUTING.md#acceptance-tests)). The full suites, unit and acceptance, check for regressions in CI on every pull request.
- Every service provider that creates `ApplicationDbContext` sets `IdentityOptions.Stores.SchemaVersion = DatabaseOptions.IdentitySchema`; Identity builds its part of the model from it. In tests use `TestDatabase.Services` or `AccessControlFixture`.
- Writing transactions are serialized by `WriteLock` (advisory lock taken when a transaction starts; `SaveChanges` always runs in a transaction; `ExecuteUpdate`/`ExecuteDelete` outside a transaction and migrations are not serialized). Run checks and the save in one transaction. Components rendered together must not share the scoped `DbContext` (or `UserManager`); use `IDbContextFactory`.
- Schema changes need an EF Core migration (`dotnet ef migrations add <Name>` in `Slotter/`).
- OpenSpec: changes live in `openspec/changes/`, specs in `openspec/specs/` (current behavior). Write MODIFIED and REMOVED deltas against `openspec/specs/`; if a change builds on another open change, merge that one first. CI runs `openspec validate --all --strict`, `dotnet test Slotter.Tests` and the acceptance tests.
- `.claude/skills/` holds copies of `.agents/skills/`, not symlinks (symlinks break on Windows without `core.symlinks`). After `openspec update`, replace any new symlinks with copies.
- Keep this file up to date when rules or conventions change.
