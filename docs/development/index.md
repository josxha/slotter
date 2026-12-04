# Development

## Build and test

Requires the .NET 10 SDK.

```sh
dotnet run --project Slotter
dotnet test
```

## Workflow

- Changes are made spec-driven with [OpenSpec](https://github.com/Fission-AI/OpenSpec): proposal, design, spec deltas and tasks in `openspec/changes/<change>/`, accepted specs in `openspec/specs/`.
- `openspec/specs/` describes the current behavior. A pull request archives its change (`openspec archive <change>`), which merges the spec deltas into `openspec/specs/`.
- CI (`.github/workflows/ci.yml`) runs `dotnet test` and `openspec validate --all --strict` on every pull request.
- Rules for code, commits and docs are in [`AGENTS.md`](https://github.com/josxha/slotter/blob/main/AGENTS.md).
- Technical decisions: [decision log](decisions.md). Architecture: [arc42 documentation](architecture.md).

## Documentation

This site is built with [Zensical](https://zensical.org) from `docs/` and `zensical.toml`, and deployed to GitHub Pages on every push to `main`. Pull requests build it to catch errors.

```sh
pip install -r requirements-docs.txt
zensical serve
```

Preview at http://localhost:8000. Add new pages to `nav` in `zensical.toml`. The Zensical version is pinned in `requirements-docs.txt` for CI and local builds.
