# ADR-0009: GitHub Flow, Conventional Commits and automated SemVer releases

- **Status:** Accepted
- **Date:** 2026-12-12

## Context

The project needs clear rules for branches, commit messages and versions. It has a single maintainer, no old versions to support, and every change on `main` is deployed through GitOps. The history should also show professional practices for a portfolio.

## Decision

- **Branching:** GitHub Flow. `main` is protected; work happens in short-lived branches named after their Linear issue (`ask-12-daily-check-in`) and merged by squash.
- **Commits:** Conventional Commits for the **pull request title**, which becomes the single commit on `main`. A PR title check in CI enforces the format, the allowed types and the allowed scopes. Commits inside a branch are not checked, because squash merging discards them.
- **Versioning:** Semantic Versioning, starting at `0.1.0`. release-please generates the changelog, version bumps, tags and GitHub releases.

## Consequences

- Linear, readable history where each commit on `main` maps to one pull request and one issue.
- Releases and the changelog are automatic and consistent.
- No local Git hooks to install: the rules that matter are enforced in CI, where they cannot be skipped.
- The commit type is not part of the branch name; it is chosen once, in the pull request title.
- GitFlow's `develop` and `release/*` branches are not used. If the project ever needs to maintain several released versions, this decision should be revisited.
