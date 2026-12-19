# Contributing

Issues and pull requests are welcome. By contributing you agree that your contributions are licensed under the [MIT License](LICENSE). This project follows the [Code of Conduct](CODE_OF_CONDUCT.md).

Where to read:

- **People** start with the [contributing guide](https://josxha.github.io/slotter/development/) on the documentation site: reporting issues, working with an AI agent in the cloud or on your computer, setting up Windows, macOS or Linux, and trying a pull request.
- **Coding agents** follow [AGENTS.md](AGENTS.md) (rules for code, commits, docs, guiding contributors) and this file (commands and workflow).
- **Developers** find build, test and workflow details below; architecture and technical decisions are in [`docs/development/`](docs/development/).
- Vulnerabilities: see [SECURITY.md](SECURITY.md).

## Tools

The [setup](https://josxha.github.io/slotter/development/#set-up-your-computer) lists Git, Docker, .NET 11 SDK, Node.js and PowerShell per operating system. In addition:

- EF Core CLI in the same major version as the SDK, for schema changes: `dotnet tool install -g dotnet-ef` (or `dotnet tool update -g dotnet-ef`).
- OpenSpec CLI: `npm install -g @fission-ai/openspec@<version>`, with the version used in [`.github/workflows/ci.yml`](.github/workflows/ci.yml).
- Chromium for the acceptance tests: see [Build and test](#build-and-test).
- Docker Desktop on Windows and macOS, Docker Engine on Linux: runs the database for development and tests.

## Build and test

```sh
docker compose up -d postgres mailpit   # database (port 5433) and mail catcher for dotnet run
ConnectionStrings__DefaultConnection="Host=localhost;Port=5433;Database=slotter;Username=slotter;Password=slotter" \
  dotnet run --project Slotter
dotnet build Slotter.AcceptanceTests && pwsh Slotter.AcceptanceTests/bin/Debug/net11.0/playwright.ps1 install chromium   # once
dotnet test Slotter.Tests        # full unit and integration suite (CI); locally use --filter, see below; starts its own PostgreSQL container (Testcontainers)
```

`docker compose up --build slotter-local` instead runs the checkout as Docker image (image `slotter:local`, so `docker compose up` keeps running the published `dev` image) at http://localhost:8080, also for trying a pull request: [Try a pull request](https://josxha.github.io/slotter/development/#try-a-pull-request).

- Locally, run the test classes your change touches: the ones you edited and those of the changed code (by convention `<Type>Tests`, e.g. `BookingService` → `BookingServiceTests`; search `Slotter.Tests` for the type to find others). Example: `dotnet test Slotter.Tests --filter "FullyQualifiedName~ResourceServiceTests|FullyQualifiedName~ResourceEditPageTests"`. `FullyQualifiedName~` matches a substring, so `~Bookings.` runs a whole folder. The full suites run in CI on every pull request and catch regressions.
- Run `dotnet test Slotter.Tests` in full when you change migrations, the model, `Program.cs` or service registration, `WriteLock`, or test infrastructure (`TestDatabase`, `PageTestContext`, `SlotterWebFactory`); they affect almost every test.
- Tests clone a migrated template database per test class instance, so each test starts with an empty database.
- Without Docker, set `SLOTTER_TEST_POSTGRES` to the connection string of a PostgreSQL user that may create databases; the tests then use that server. Each run creates a `slotter_test_template_<process id>` database and one `slotter_test_<guid>` database per test, and drops them; an aborted run may leave some behind.
- After changing the model: `dotnet ef migrations add <Name>` in `Slotter/`.
- Page components are tested with [bUnit](https://bunit.dev) in `Slotter.Tests/Components`: test classes derive from `PageTestContext`, which renders a page with the app's real services, a fixed clock and the MudBlazor providers, and finds fields and buttons by their label. Static account pages (sign-in, registration, account management) are posted over HTTP with `SlotterWebFactory`.
- Code coverage: `dotnet test Slotter.Tests --settings coverage.runsettings --collect "XPlat Code Coverage" --results-directory coverage` writes a Cobertura report of the `Slotter` assembly to `coverage/`; the same works for `Slotter.AcceptanceTests`.

## Acceptance tests

`Slotter.AcceptanceTests` checks spec scenarios against the running app: [Reqnroll](https://reqnroll.net) runs Gherkin scenarios against the app started on a local port with its own test database. Scenarios of UI capabilities run in Chromium through [Playwright](https://playwright.dev/dotnet/), the others call the app's services.

- The build generates one feature per capability from `openspec/specs/*/spec.md` into `obj/.../SpecFeatures/`, with the spec deltas of open changes in `openspec/changes/` applied. `Rule` is the requirement with its statement, `Scenario` the scenario, steps are the GIVEN/WHEN/THEN/AND/BUT bullets word for word. There are no hand-written feature files. The build fails if two open changes change the same requirement.
- `covered-scenarios.txt` lists the scenarios with acceptance tests (`capability: scenario`). A listed scenario fails when one of its steps has no binding, e.g. after a spec change reworded it. An unlisted scenario whose steps all have bindings fails too, so new coverage shows in review. All other scenarios are skipped.
- To cover a scenario, add bindings for its wording in `Steps/`, reusing existing ones where the meaning is the same, and add the scenario to the list. When a new binding makes other scenarios pass, check that the bindings test what each of them says before you list it.
- Cross-cutting steps (permissions, opening a page, German UI, access denied, sign-in page) use the standard phrasings in the spec rules of [`openspec/config.yaml`](https://github.com/josxha/slotter/blob/main/openspec/config.yaml), so their bindings cover new scenarios without new code.
- Every scenario gets an acceptance test, except where the test would cost much more than the behavior is worth (e.g. a different hosting environment, a rolling log file). Leave such a scenario unbound; it shows as skipped. Rules with many cases stay in `Slotter.Tests` as well.
- IDE navigation from steps to bindings does not work for the generated features; search `Steps/` for the step text.
- Steps arrange data through the app's services. Steps of UI capabilities (`*-ui`, `app-layout`, `booking-calendar`, `home-page`) act and check only through the browser; steps of the other capabilities, which state rules rather than pages, act and check through the app's services (`Steps/Service/`). Defaults for what a scenario leaves open: a user it names but does not arrange may book resources; the resource is "Prusa MK4"; a page the user may not open fails checks of its content; the clock stands still on Monday, 14 January 2030, 09:00 (Europe/Berlin), so "Monday" is today. Data the app only accepts ahead of time (e.g. a booking that has ended) is arranged with the clock set back.
- A capability whose scenarios leave the data open uses a fixed catalog, described in the summary of its step class (e.g. `ResourceSteps`). Steps that mean the same in several list pages (search, sort, copy) live in `ListSteps`; the capability of the scenario selects the page.
- Step classes are scoped to their capability with `[Scope(Feature = "<capability>")]`. A `[Scope(Scenario = …)]` on a method of such a class does not narrow the binding: Reqnroll treats the method's and the class's scopes as alternatives. Put a binding or hook for one scenario in a class without a class-level scope.
- Settings a scenario names (e.g. `App:Currency`) are applied before the app starts. Email is enabled and goes to a fake that records messages or fails on request; `UseSmtp` keeps the real SMTP service for delivery scenarios.
- Only systems outside Slotter are replaced, never Slotter's own services: the clock, email, the LDAP directory (`ILdapDirectory`, fake in `SlotterServer.Ldap`) and the OpenID Connect provider (`UseOidc`, test scheme in `SlotterServer.Oidc`). Code that only talks to the real system is marked `[ExcludeFromCodeCoverage]`.
- Account pages (sign-in, registration, two-factor authentication, account settings) are static forms. Service steps of account capabilities post them over HTTP with `AccountClient`, which keeps cookies like a browser.
- `dotnet test Slotter.AcceptanceTests` runs only these tests. The full suite takes long and runs in CI on every pull request; locally, run single scenarios with `--filter "DisplayName~<scenario name>"` or one capability with `--filter "FeatureTitle=<capability>"`. Escape `(`, `)`, `|`, `&`, `!`, `=` and `~` in a scenario name with `\`. `HEADED=1` shows the browser; `SLOTTER_TEST_BROWSER=<path>` uses an installed Chromium or Chrome instead of the one Playwright installs.
- A failing scenario prints the page and saves a Playwright trace to `SLOTTER_TEST_TRACES`, by default `Slotter.AcceptanceTests/bin/Debug/net11.0/TestResults/playwright/`; open it at [trace.playwright.dev](https://trace.playwright.dev). CI runs the scenarios in three shards (`acceptance (booking-ui)`, `acceptance (other-ui)`, `acceptance (service)`) and uploads the traces as artifact `playwright-traces-<shard>`; the check `acceptance` passes when all shards pass.

## Change workflow

Slotter is developed spec-driven with [OpenSpec](https://github.com/Fission-AI/OpenSpec). The specs in `openspec/specs/` describe what Slotter does. Code, tests and docs implement them.

### Spec change or not

The specs are the source of Slotter: implementing them with other technology (e.g. PHP instead of .NET) should give a Slotter that behaves the same. They state what Slotter does and must achieve, not how it looks or is built. First decide whether your change touches them. Ask: does it change what the spec requires, or only how Slotter meets it?

| | Spec change | No spec change |
|---|---|---|
| Affects | What Slotter does and must achieve | How Slotter looks or is built, while the specs still hold |
| Examples | New feature, changed booking rule, new permission, text, URL, configuration key, a required distinction or quality constraint (e.g. contrast) | Button colour, component choice (e.g. chips or list), layout details, refactoring, performance, library update, tests, CI, docs, code that does not match the spec yet |
| OpenSpec change | Yes, in `openspec/changes/<change>/` | No |

Concrete design (colours, components) lives in the theme and components in the code. Technical choices (language, library, data model, architecture) go into the [decision log](docs/development/decisions.md).

### Steps

1. **Issue**: describe the change in an [issue](https://github.com/josxha/slotter/issues/new/choose) with a template. A maintainer adds a priority label (`P1` highest to `P4`).
2. **Branch**: create a branch from `main`.
3. **Spec change only – proposal**: create an OpenSpec change with proposal, design, spec deltas and tasks (agent skill `openspec-propose`; to think an idea through first, `openspec-explore`).
4. **Draft pull request**: push the branch and open a [draft pull request](https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/proposing-changes-to-your-work-with-pull-requests/creating-a-pull-request). Title in [Conventional Commits](https://www.conventionalcommits.org) form (e.g. `feat: …`, `fix: …`), link the issue. If the UI changes, add screenshots of each changed page to the description (drag them into the text field on GitHub). For a spec change, ask a maintainer in the pull request to review the proposal before you implement it. Reviewers try it as described in [Try a pull request](https://josxha.github.io/slotter/development/#try-a-pull-request). Until a contributor's first pull request is merged, CI for each push from their fork may wait for a maintainer's approval (repository setting for fork pull request workflows).
5. **Implement**: code, tests in `Slotter.Tests`, acceptance tests in `Slotter.AcceptanceTests` for every scenario the pull request adds or changes, docs in `docs/` (spec change: check off the tasks of the change). Run the `Slotter.Tests` classes your change touches (see [Build and test](#build-and-test)), the [acceptance scenarios](#acceptance-tests) you added or changed, and `openspec validate --all --strict`.
6. **AI review**: ask your AI agent to review the pull request for bugs and maintainability, or use a review tool on GitHub. Fix the findings, then [answer and resolve](https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/reviewing-changes-in-pull-requests/commenting-on-a-pull-request) each comment thread.
7. **Spec change only – human review**: keep the draft and ask a maintainer in the pull request to review it. The maintainer may request changes to code, docs and the OpenSpec change.
8. **Spec change only – archive**: after approval, archive the change (`openspec archive <change>`) in a separate commit. This merges the spec deltas into `openspec/specs/`. Update spec links in `docs/` from `openspec/changes/` to `openspec/specs/`.
9. **Ready**: mark the pull request [ready for review](https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/proposing-changes-to-your-work-with-pull-requests/changing-the-stage-of-a-pull-request). A draft means steps are missing; ready means only review and merge are left.
10. **Merge**: a maintainer reviews the pull request (for a spec change only the archive commit) and enables [auto-merge](https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/incorporating-changes-from-a-pull-request/automatically-merging-a-pull-request); GitHub merges into `main` once the required CI checks pass. If changes are needed, the maintainer requests them and converts the pull request back to a draft. The author fixes them, answers and resolves the threads and marks the pull request ready again.

CI (`.github/workflows/ci.yml`) runs the tests, the acceptance tests and `openspec validate --all --strict` on every pull request; `.github/workflows/docker.yml` builds the Docker image. All four are required for merging. The test jobs upload code coverage to [Codecov](https://codecov.io/gh/josxha/slotter), which comments on the pull request. Its check `codecov/project` fails if coverage drops below that of the base commit, `codecov/project/minimum` if it drops below 85 %, `codecov/patch` if they cover less than 90 % of the lines the pull request adds or changes. Rules for code, commits and docs: [`AGENTS.md`](AGENTS.md). Architecture: [arc42 documentation](docs/development/architecture.md).

## Local services

### Email

`docker compose up -d mailpit` starts [Mailpit](https://mailpit.axllent.org/) (UI at http://localhost:8025). For `dotnet run`, add to `Slotter/appsettings.Development.json`:

```json
"Email": { "Enabled": true, "Host": "localhost", "Port": 1025, "Security": "None", "FromAddress": "slotter@localhost" },
"App": { "PublicUrl": "http://localhost:5147/" }
```

### Sign-in providers

`compose.yaml` contains an OpenID Connect test provider under the profile `oidc`. Its login form accepts any user name as `sub` and a JSON object with further claims, e.g. `{"preferred_username": "anna", "email": "anna@example.org", "given_name": "Anna", "family_name": "Muster"}`.

```sh
docker compose --profile oidc up -d oidc
cd Slotter
Oidc__Enabled=true Oidc__Authority=http://localhost:8090/default Oidc__ClientId=slotter \
  Oidc__ClientSecret=secret Oidc__RequireHttpsMetadata=false dotnet run
```

## Documentation site

The [documentation site](https://josxha.github.io/slotter/) is built with [Zensical](https://zensical.org) from `docs/` and `zensical.toml`, and deployed to GitHub Pages on every push to `main`. Pull requests build it to catch errors.

```sh
pip install -r requirements-docs.txt
zensical serve
```

Preview at http://localhost:8000. Add new pages to `nav` in `zensical.toml`. The Zensical version is pinned in `requirements-docs.txt` for CI and local builds.
