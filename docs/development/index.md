# Development

How to change Slotter: from an idea to a merged pull request. You do not need to be a developer. An AI coding agent (any that reads [`AGENTS.md`](https://github.com/josxha/slotter/blob/main/AGENTS.md)) can lead you through every step and run the commands for you.

## What you need

- A [GitHub account](https://github.com/signup).
- [Git](https://git-scm.com/downloads).
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- [Docker](https://docs.docker.com/get-started/get-docker/) (Docker Desktop on Windows and macOS): runs the database for development and tests.
- [Node.js](https://nodejs.org/en/download) and the OpenSpec CLI: `npm install -g @fission-ai/openspec@2.3.0`.
- Optional: an AI coding agent.

## Build and test

```sh
docker compose up -d postgres   # database for dotnet run (default connection string)
dotnet run --project Slotter
dotnet test                     # starts its own PostgreSQL container (Testcontainers)
```

- Tests clone a migrated template database per test class instance, so each test starts with an empty database.
- Without Docker, set `SLOTTER_TEST_POSTGRES` to the connection string of a PostgreSQL user that may create databases; the tests then use that server. Each run creates a `slotter_test_template_<process id>` database and one `slotter_test_<guid>` database per test, and drops them; an aborted run may leave some behind.
- After changing the model: `dotnet ef migrations add <Name>` in `Slotter/`.

## Change workflow

Slotter is developed spec-driven with [OpenSpec](https://github.com/Fission-AI/OpenSpec). The specs in `openspec/specs/` describe what Slotter does. Code, tests and docs implement them.

### Spec change or implementation change

First decide which kind of change you make. Ask: would every other system that implements the same specs have to change too?

| | Spec change | Implementation change |
|---|---|---|
| Affects | Behavior every implementation of the specs shows | Only this implementation; the specs stay true |
| Examples | New feature, changed booking rule, new permission, new configuration key, a case the specs leave open | Button colour, layout, refactoring, performance, dependency update, code that does not match the spec, docs |
| OpenSpec change | Yes, in `openspec/changes/<change>/` | No |

Technical choices of either kind (library, data model, architecture) go into the [decision log](decisions.md).

### Steps

1. **Issue**: describe the change in an [issue](https://github.com/josxha/slotter/issues/new/choose) with a template. Add a priority label (`P1` highest to `P4`).
2. **Branch**: create a branch from `main`.
3. **Spec change only – proposal**: create an OpenSpec change with proposal, design, spec deltas and tasks (agent skill `openspec-propose`; to think an idea through first, `openspec-explore`). A person reviews it before implementation.
4. **Implement**: code, tests in `Slotter.Tests`, docs in `docs/`. Check off the tasks of the change. Run `dotnet test` and `openspec validate --all --strict`.
5. **Draft pull request**: title in [Conventional Commits](https://www.conventionalcommits.org) form (e.g. `feat: …`, `fix: …`), link the issue.
6. **AI review**: an AI code review checks the pull request. Fix the findings, answer and resolve each thread.
7. **Human review**: mark the pull request ready for review. The reviewer may request changes to code, docs and the OpenSpec change.
8. **Spec change only – archive**: after approval, archive the change (`openspec archive <change>`). This merges the spec deltas into `openspec/specs/`. Update spec links in `docs/` from `openspec/changes/` to `openspec/specs/`.
9. **Merge** into `main`.

CI (`.github/workflows/ci.yml`) runs `dotnet test` and `openspec validate --all --strict` on every pull request. Rules for code, commits and docs: [`AGENTS.md`](https://github.com/josxha/slotter/blob/main/AGENTS.md). Architecture: [arc42 documentation](architecture.md).

## Documentation

This site is built with [Zensical](https://zensical.org) from `docs/` and `zensical.toml`, and deployed to GitHub Pages on every push to `main`. Pull requests build it to catch errors.

```sh
pip install -r requirements-docs.txt
zensical serve
```

Preview at http://localhost:8000. Add new pages to `nav` in `zensical.toml`. The Zensical version is pinned in `requirements-docs.txt` for CI and local builds.
