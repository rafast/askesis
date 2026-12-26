# Contributing to Askesis

These rules keep the history readable, releases automatic and `main` always deployable.

## Branching model: GitHub Flow

`main` is the only long-lived branch. It is protected and always deployable.

1. Pick or create a Linear issue describing the change.
2. In Linear, use **Copy git branch name** (Cmd/Ctrl+Shift+.) and create a short-lived branch from `main`: `git switch -c ask-12-daily-check-in`.
3. Open the pull request with `gh pr create` (add `--draft` to open it early). Its title follows Conventional Commits.
4. CI must pass: `verify`, `gitleaks`, CodeQL and the PR title check. `ios` is not in that list. A change in the app needs `scripts/verify-ios.sh` run by the author and by the reviewer.
5. **Squash and merge.** The PR title becomes the commit message on `main`.
6. Delete the branch.

Why not GitFlow: there is no parallel support of old versions and every merge goes to production through GitOps, so `develop` and `release/*` branches would only add overhead. See [ADR-0009](../docs/adr/0009-branching-and-versioning.md).

## Branch names

```
<linear-issue-key>-<short-description>
```

- Copied from the Linear issue, for example `ask-12-daily-check-in` or `ask-31-garmin-token-refresh`.
- The issue key in the name is what links the branch and its pull request to the issue.
- Every branch needs an issue: create one in Linear first.
- Bot branches (`dependabot/*`, `release-please--*`) have no issue.

## Commit messages: Conventional Commits

Pull requests are squash merged, so the **pull request title** becomes the commit on `main`. It must follow Conventional Commits:

```
<type>(<scope>): <summary>
```

- Summary in English, imperative mood, starting in lowercase (acronyms such as API are fine), no final period; the whole title fits in 72 characters.
- Example: `feat(daimon): recommend rest day when body battery is low`
- The [PR title check](workflows/pr-title.yml) validates the type, the scope and the summary.
- Commits inside a branch are free-form, but writing them in the same format is good practice.
### Types

| Type | Use for | Release |
| --- | --- | --- |
| `feat` | A new feature | minor |
| `fix` | A bug fix | patch |
| `perf` | A performance improvement | patch |
| `refactor` | Code change with no behavior change | none |
| `test` | Adding or fixing tests | none |
| `docs` | Documentation only | none |
| `build` | Build system or dependencies | none |
| `ci` | CI/CD configuration | none |
| `chore` | Maintenance that fits nowhere else | none |
| `revert` | Reverts a previous commit | patch |
| `security` | Security fix or hardening | patch |

A `!` after the type/scope (`feat(api)!: ...`) or a `BREAKING CHANGE:` footer triggers a major release (minor while the version is `0.x`).

### Scopes

| Scope | Area |
| --- | --- |
| `api` | ASP.NET Core API |
| `daimon` | The AI agent |
| `ingestion` | Wearable data ingestion |
| `domain` | Domain model |
| `db` | Database and migrations |
| `ios` | The iOS app |
| `infra` | Kubernetes, Docker |
| `ci` | GitHub Actions |
| `docs` | Documentation |
| `deps` | Dependency updates |

The scope is optional when a change spans several areas. The allowed types and scopes are listed in the [PR title check](workflows/pr-title.yml).

## Versioning: Semantic Versioning

- Versions follow [SemVer](https://semver.org): `MAJOR.MINOR.PATCH`, starting at `0.1.0`.
- Releases are automated by [release-please](https://github.com/googleapis/release-please): it reads the commits on `main`, opens a release PR with the next version and the `CHANGELOG.md`, and creates the Git tag (`v0.2.0`) and GitHub release when that PR is merged.
- Never edit `CHANGELOG.md` or version numbers by hand.
- CI does not start by itself on the release PR, because a workflow opened it with its own token. Close and reopen the PR to run the checks.

### What each number means

Askesis is an application, not a library. Its public API is:

- the HTTP API contract used by the iOS app and other clients;
- the database schema and its migrations;
- the configuration and environment variables needed to run it;
- data export and import formats.

| Bump | When | Examples |
| --- | --- | --- |
| MAJOR | A change breaks the public API or an upgrade needs manual action | Remove or rename an endpoint or field; a migration that needs manual data steps; a new required environment variable with no default |
| MINOR | New functionality that stays backward compatible | A new endpoint; a new Daimon capability; a new optional setting |
| PATCH | Backward-compatible fixes | A bug fix; a security patch; a performance improvement |

`docs`, `refactor`, `test`, `ci`, `build` and `chore` commits do not produce a release.

### The 0.x phase

- While the version is `0.x`, the API is not stable: breaking changes and new features bump MINOR (`0.3.0` → `0.4.0`), and fixes bump PATCH.
- `1.0.0` is released when the first version (Phase 1) is in daily use and the HTTP API is documented with OpenAPI. To release it, add the footer `Release-As: 1.0.0` to a commit on `main`.

### One version for the whole repository

- The API, the Daimon agent and the iOS app share one version.
- Container images are tagged with the version and the commit SHA, for example `askesis-api:0.4.1` and `askesis-api:sha-1a2b3c4`.
- If components start releasing independently, switch release-please to one version per package.

## Pull requests

- Title follows Conventional Commits. The title and the body become the squash commit, so the reason for a change stays in the Git history.
- One logical change per PR; prefer small PRs.
- Keep `Closes ASK-12` in the description (the template has it), so Linear closes the issue on merge.

## Local setup

Requires the .NET 10 SDK, Docker, Xcode 27 and the [GitHub CLI](https://cli.github.com) (`gh auth login`). Run `scripts/verify.sh` before you push: it is the same script CI runs, and `--fast` skips what needs Docker. Run `scripts/verify-ios.sh` when `src/ios` changes. There are no Git hooks to install: the rules are enforced in CI.

## A second clone for an implementer agent

An agent that implements a card works in its own clone, with an empty database next to the developer's one ([ADR-0028](../docs/adr/0028-implementer-reviewer-and-qa.md)):

```bash
git clone https://github.com/rafast/askesis.git ../askesis-implementer
```

```bash
../askesis-implementer/scripts/prepare-implementer.sh
```

The script writes the `.env` file, which Git ignores and `docker compose` reads. Run it **before** the first `docker compose`: without it, that folder uses the developer's database.

### With Orca

[Orca](https://orca.dev) creates one worktree per card inside that clone, on the branch that Linear suggests, and [`orca.yaml`](../orca.yaml) runs the same script in it before the agent starts.

Once:

1. Add the clone to Orca, not the developer's folder.
2. In **Settings → Agents**, remove the option that skips the approval of commands, such as `--yolo`. Orca adds it by default, and a worktree does not keep an agent away from the rest of the machine.

For each card, create a workspace from the Linear issue and send the prompt that Orca fills in, which holds the number and the link of the card. [AGENTS.md](../AGENTS.md#implementing-a-card) tells the agent the rest.

The worktrees share one database, so work on one card at a time. To empty that database, name the project, because without the name the command may delete the developer's data:

```bash
docker compose --project-name askesis-implementer down --volumes
```

### Running the host

`scripts/run-host.sh` starts the database of the folder it is in and runs the host against it. The tests need none of this: they start their own PostgreSQL.

## Linear and GitHub

Linear's GitHub integration links issues, branches and pull requests and moves issues through *In Progress*, *In Review* and *Done*. The settings are recorded in [ADR-0010](../docs/adr/0010-linear-github-integration.md).

## Working with coding agents

Agents follow [AGENTS.md](../AGENTS.md), the single source of their instructions; `CLAUDE.md` only points to it. When a pull request changes a convention, update `AGENTS.md` in the same pull request. See [ADR-0017](../docs/adr/0017-agent-harness.md).

## Engineering standards

How quality is handled at every level, from versioning to observability and agent evals: [docs/engineering-standards.md](../docs/engineering-standards.md).

## Architecture decisions

Significant decisions are recorded as ADRs in [`docs/adr/`](../docs/adr/), using the [template](../docs/adr/0000-template.md).
