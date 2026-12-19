# Contributing

Anyone can improve Slotter: report a problem, suggest a feature or change it yourself. You do not need to be a developer. Slotter is developed with AI coding agents: you describe what you want and review the result; the agent writes code, tests and documentation and follows the project rules in [`AGENTS.md`](https://github.com/josxha/slotter/blob/main/AGENTS.md).

This page covers what you as a person need to do. Commands, tests and the detailed workflow for agents and developers are in [`CONTRIBUTING.md`](https://github.com/josxha/slotter/blob/main/CONTRIBUTING.md).

## Report or suggest

Open an [issue](https://github.com/josxha/slotter/issues/new/choose) with the bug report, feature request or question template. This needs only a [GitHub account](https://github.com/signup). Report vulnerabilities as described in the [security policy](https://github.com/josxha/slotter/blob/main/SECURITY.md).

## Change Slotter

Choose where your AI agent works:

| | In the cloud | On your computer |
|---|---|---|
| Examples | A coding agent that works on GitHub repositories in the cloud | A coding agent in your terminal or editor |
| Setup | A GitHub account connected to the agent | The [tools below](#set-up-your-computer) |
| The agent | Works on its own copy, pushes a branch and opens a pull request | Works in your copy of the repository |
| You try the result | By [running the pull request](#try-a-pull-request) with Docker (from a fork: [run its branch](#pull-requests-from-forks)) | By [running your copy](#run-your-copy) |

Without write access to this repository, the agent works on your [fork](https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/working-with-forks/fork-a-repo) and opens the pull request from there.

### Your part

1. **Describe the goal** in plain words, in an issue or directly to the agent. The agent restates it and decides whether it is a spec change.
2. **Spec change only – review the proposal.** The [specs](https://github.com/josxha/slotter/tree/main/openspec/specs) describe what Slotter does, not how it looks or is built. A new feature, a changed rule, permission or text changes the specs; a colour, layout or refactoring does not. For a spec change the agent first writes a proposal in a draft pull request. Read it and confirm, or ask for changes, before anything is built.
3. **Let the agent build it.** It implements the change, runs the tests, updates the docs, opens a draft pull request with screenshots of changed pages and has it reviewed by an AI reviewer.
4. **Try it.** Look at the screenshots in the pull request and [run it](#try-a-pull-request). Tell the agent what to change.
5. **Ask for review.** A maintainer reviews the pull request and merges it, or asks for changes.

The agent asks before steps others can see, such as pushing or opening a pull request. Full workflow: [change workflow](https://github.com/josxha/slotter/blob/main/CONTRIBUTING.md#change-workflow).

## Try a pull request

Every pull request from this repository gets a Docker image `ghcr.io/josxha/slotter:pr-<number>`, updated on every push. Running it needs only [Docker](https://docs.docker.com/get-started/get-docker/) and a copy of the repository ([set up your computer](#set-up-your-computer), steps 1 and 2). In the repository folder, run (example for pull request 123):

=== "Windows"

    In PowerShell:

    ```powershell
    $env:SLOTTER_IMAGE = "ghcr.io/josxha/slotter:pr-123"
    docker compose down -v
    docker compose up --no-build
    ```

    Afterwards, `Remove-Item Env:SLOTTER_IMAGE` or open a new window, so later commands use the default image again.

=== "macOS"

    In Terminal:

    ```sh
    docker compose down -v
    SLOTTER_IMAGE=ghcr.io/josxha/slotter:pr-123 docker compose up --no-build
    ```

=== "Linux"

    ```sh
    docker compose down -v
    SLOTTER_IMAGE=ghcr.io/josxha/slotter:pr-123 docker compose up --no-build
    ```

Open http://localhost:8080 and register: the first account becomes administrator. Sent emails appear at http://localhost:8025. Stop Slotter with ++ctrl+c++. `docker compose down -v` deletes all data; do this before switching to another pull request, as a database cannot go back to an older version.

If the image is not found, the pull request comes from a fork (see below) or its image is still being built; the check "docker" on the pull request shows when it is done.

### Pull requests from forks

Pull requests from forks get no image. Get their branch and build it (example for pull request 123):

```sh
git fetch origin pull/123/head:pr-123
git switch pr-123
docker compose down -v
docker compose up --build
```

`git switch main` returns to the main branch.

## Set up your computer

Only needed to try pull requests or to let an agent work on your computer.

1. Install the tools:

    === "Windows"

        In PowerShell, with [winget](https://learn.microsoft.com/windows/package-manager/winget/):

        ```powershell
        winget install Git.Git Docker.DockerDesktop
        # for an agent on your computer:
        winget install Microsoft.DotNet.SDK.11 OpenJS.NodeJS.LTS Microsoft.PowerShell
        ```

        Start Docker Desktop once after installing it.

    === "macOS"

        With [Homebrew](https://brew.sh):

        ```sh
        brew install git
        brew install --cask docker-desktop
        # for an agent on your computer:
        brew install --cask dotnet-sdk powershell
        brew install node
        ```

        Start Docker Desktop once after installing it.

    === "Linux"

        Install [Git](https://git-scm.com/downloads/linux) and [Docker Engine](https://docs.docker.com/engine/install/) with the package manager of your distribution, and allow your user to [run Docker](https://docs.docker.com/engine/install/linux-postinstall/). For an agent on your computer, also install the [.NET 11 SDK](https://learn.microsoft.com/dotnet/core/install/linux), [Node.js](https://nodejs.org/en/download) and [PowerShell](https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-linux).

    For an agent on your computer, also install an AI coding agent of your choice.

2. Get a copy of the repository:

    ```sh
    git clone https://github.com/josxha/slotter.git
    cd slotter
    ```

3. For an agent on your computer: start it in this folder and tell it what you want. It checks the remaining prerequisites and installs what is missing, such as the browser for the tests.

## Run your copy

To run the code in your folder, e.g. a branch your agent is working on, build it with Docker:

```sh
docker compose down -v
docker compose up --build
```

Slotter starts at http://localhost:8080, as for a [pull request](#try-a-pull-request).

## Learn more

- [`CONTRIBUTING.md`](https://github.com/josxha/slotter/blob/main/CONTRIBUTING.md): change workflow, build and test, documentation.
- [`AGENTS.md`](https://github.com/josxha/slotter/blob/main/AGENTS.md): rules for code, commits and documentation.
- [Architecture](architecture.md) and [decision log](decisions.md).
