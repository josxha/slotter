# Contributing

Issues and pull requests are welcome. By contributing you agree that your contributions are licensed under the [MIT License](LICENSE).

## Before you start

- For larger changes, open an issue first to agree on the scope. Use the bug report, feature request or question template; report vulnerabilities as described in [SECURITY.md](SECURITY.md).
- Read the [development guide](https://josxha.github.io/slotter/development/) (build, test, OpenSpec workflow, docs preview).
- Rules for code, commits and documentation are in [AGENTS.md](AGENTS.md). They apply to humans and coding agents alike.

## Pull requests

- Title in [Conventional Commits](https://www.conventionalcommits.org/) format, e.g. `feat: add resource management`.
- New behavior is specified as an OpenSpec change in `openspec/changes/` and covered by tests in `Slotter.Tests`.
- `dotnet test` passes.
- Documentation in `docs/` is updated where users, operators or contributors are affected.
- Keep the pull request in draft until it is ready for review.

## Code of conduct

This project follows the [Code of Conduct](CODE_OF_CONDUCT.md).
