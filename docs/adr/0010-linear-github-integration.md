# ADR-0010: Linear for issues, linked to GitHub by its native integration

- **Status:** Accepted
- **Date:** 2026-12-12

## Context

Work is planned in Linear, while code and pull requests live on GitHub. Issues, branches and pull requests must stay linked, and issue statuses should follow the pull requests without manual updates. The project should rely on widely used tools instead of custom tooling, so effort goes into the application.

## Decision

- **Linear** is the issue tracker. Every change starts from a Linear issue in the `ASK` team. The issue label sets the change type (Feature, Bug, Improvement, Chore).
- **Linear's GitHub integration**, installed only on the `askesis` repository, links branches and pull requests to issues and posts a link back on each pull request.
- **Branches** are created from the issue with Linear's *Copy git branch name* (Cmd/Ctrl+Shift+.). The workspace branch format has no user prefix, so names look like `ask-12-daily-check-in`.
- **Pull requests** are opened with the GitHub CLI (`gh pr create`) or the GitHub web UI. The template includes `Closes ASK-<n>`.
- **Status automation** for the `ASK` team (Settings → Team → Workflow):
  - branch pushed or draft pull request → *In Progress*;
  - pull request opened or review requested → *In Review*;
  - pull request merged into `main` → *Done*.
- **Off:** automatic issue creation for unlinked pull requests (Dependabot and release-please pull requests would flood the backlog), Linear Releases (Business plan only; release-please covers it) and Linear's coding agent.
- **Code review** stays on GitHub, where it is public.

## Alternatives considered

- **A custom CLI (askesis-flow).** A .NET tool that created typed branches from issues, opened pull requests and validated commits in Git hooks. It was built and discarded before merge: it duplicated what Linear, the GitHub CLI and a PR title check already do, and added a component to maintain outside the MVP.
- **Local commit linting (commitlint or cocogitto with Lefthook).** Widely used, but redundant with squash merging: only the pull request title reaches `main`, and CI already checks it.
- **GitHub Issues.** Simpler, but Linear's planning views, cycles and GitHub automation fit the roadmap better.

## Consequences

- No custom tooling and no local setup beyond the .NET SDK and the GitHub CLI.
- Issue status reflects the real state of the code without manual updates.
- The flow depends on Linear's integration settings, which live outside the repository. They are documented here and must be recreated if the workspace changes.
- Well-written issues, a protected `main` and CI gates are also the base for a future agentic pipeline, where agents with specific roles (planning, implementation, review, security) pick up Linear issues and open pull requests through the same flow.
