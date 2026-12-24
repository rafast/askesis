# ADR-0017: Agent harness: instructions in one place, rules the machine checks

- **Status:** Accepted, refined by [ADR-0028](0028-implementer-reviewer-and-qa.md)
- **Date:** 2026-12-21

## Context

Most of Askesis's code will be written with coding agents (Claude Code, and possibly Codex or Cursor). Agents follow written conventions unevenly and stop when a task looks done. A convention that lives only in someone's head, or in a document the agent never reads, will be broken.

The engineering standards already say that rules are automated. This ADR applies that to agents: what they read, how they verify their own work and what is deferred to the future agentic pipeline (ADR-0010). The design borrows the harness of Milan Jovanović's public [modular-monolith](https://github.com/m-jovanovic/modular-monolith) reference, adapted to this project.

## Decision

### Instructions

- **`AGENTS.md`** at the root is the single source of agent instructions. It is short and holds what an agent cannot discover by reading the code: the workflow, domain invariants, module boundaries, the verification rule, guardrails and pointers to the glossary, ADRs and standards.
- **`CLAUDE.md`** holds one line, `@AGENTS.md`, so Claude Code and other agents read the same file.
- **`docs/agents/`** holds material only some tasks need, reached by pointers from `AGENTS.md`: how to use the issue tracker and how to read the domain docs.
- Commands, folder layout and package scripts are left to the code and its config, where they cannot go stale.
- A change to a convention updates `AGENTS.md` in the same pull request.

### Verification

- **`scripts/verify.sh`** is the single verification command, created with the application skeleton.
  - `--fast` runs without Docker: build with zero warnings, formatting check, architecture tests and unit tests.
  - The full mode adds integration tests with PostgreSQL (Testcontainers) and the frontend build.
- **CI calls the same script**, so local and CI verification cannot drift.
- An agent's task is done only when `verify.sh` passes, and the agent reports its output.

### Rules the machine checks

- The module and schema boundaries of ADR-0013 and ADR-0014 are enforced by **architecture tests with NetArchTest**, plus a test that reads each module's EF Core model and checks its schema.
- Each architecture test's **failure message explains the fix**, for example which interface to call instead. The agent corrects itself from the message, without a separate troubleshooting document.
- Architecture tests are never weakened, skipped or deleted to make a change pass. Changing a rule needs a new ADR.

### Authorship

- Commits use the developer's Git identity.
- AI co-author trailers (`Co-Authored-By`) are kept: the project shows openly how it is built.

### Deferred to the agentic pipeline

These earn their cost only when several agents work in parallel or unattended:

- one Git worktree per task, made mandatory in `AGENTS.md`;
- a Claude Code `PreToolUse` hook that blocks edits outside worktrees;
- project skills (runbooks) for repeated tasks, written after real use shows which tasks repeat;
- `AGENTS.md` files per folder, when a layer has rules of its own;
- a sandboxed dev container with an outbound firewall, on a machine or VM isolated from the home network and from production. It never has access to real health data: it uses the synthetic data source (ADR-0015).

### Not adopted

- **Local Git hooks** (pre-commit, commit-msg). ADR-0010 keeps the setup free of hooks; `verify.sh`, CI and the `main` ruleset cover the same checks.
- **Rejecting AI attribution** in commits, which the reference repository does.

## Consequences

- Any agent gets the project's rules from one file, without the developer repeating them in prompts.
- Boundary violations fail fast with a message that says how to fix them, so agents need less supervision.
- One verification command keeps "it passes on my machine" and "it passes in CI" the same statement.
- `AGENTS.md` can rot like any document. Keeping it short and updating it with each convention change is the mitigation, checked in the pull request template.
- Without worktrees and a sandbox, agents run in the developer's checkout under human supervision. Unattended runs wait for the pipeline.
