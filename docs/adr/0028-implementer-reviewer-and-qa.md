# ADR-0028: One agent implements, another reviews, the developer tests

- **Status:** Accepted
- **Date:** 2026-12-24

This ADR refines [ADR-0017](0017-agent-harness.md). The single `AGENTS.md`, `scripts/verify.sh` and the architecture tests stay as decided there.

## Context

Until now one agent designed, wrote and checked each change, and the developer reviewed the pull request. The developer now wants to use other coding agents, such as Grok in Cursor, to write the code, and to spend their own time testing the application.

What exists today does not support that on its own:

- CI checks what the tests cover, and the agent that writes the code also writes the tests.
- The `main` ruleset requires no approval. The pull requests are opened with the developer's account, and GitHub does not let an author approve their own pull request.
- An agent with a terminal on the developer's machine can reach the local database, which holds real health data. The provider of that agent would receive whatever it reads.
- The developer must be able to explain and improve this code without having written it.

## Decision

### Roles

| Role | Who | Does |
| --- | --- | --- |
| Architect | Claude Code | Writes the cards and the ADRs, with the developer's decisions. |
| Implementer | Any coding agent | Turns one card into one pull request. |
| Reviewer | Claude Code | Reviews the pull request against the card, the ADRs and the tests. Never reviews its own code. |
| QA and owner | The developer | Tests by hand, merges the critical changes and releases. |

### The path of a change

1. The architect writes the **card** in Linear, from the [card template](../agents/implementation-cards.md). A card is one small pull request, and it holds all the implementer needs.
2. The implementer opens a pull request that passes `scripts/verify.sh`.
3. CI runs and the reviewer reviews. Problems go back to the implementer.
4. The pull request is merged.
5. The developer runs the manual test of the card on `main`. A failure becomes a new card.
6. The developer merges the release pull request. Only then does production change (ADR-0021), so an untested change on `main` never reaches it.

### Who merges

- **The developer merges critical changes:** sign-in and authorization, safety rules and texts, the agent loop and its prompts, migrations, data erasure, CI workflows, scripts, manifests, ADRs, `AGENTS.md` and architecture tests. The card says so.
- **The other changes can be merged automatically** after CI and the review pass.
- Automatic merge is **not on yet**. In the first three to five pull requests the review happens in a Claude Code session and the developer merges everything. After them, the review becomes a required check, another check keeps critical paths out of the automatic merge, and only then is it turned on.

The `homelab` repository is not handed to an implementer, because it holds the platform and its secrets.

### Isolation of the implementer

- The implementer works in **its own clone**, never in the developer's folder.
- That clone has **its own empty database**, with another project name and port. Tests and manual checks use synthetic data.
- It does not read the Keychain, does not call Garmin and does not use the developer's database.
- These are rules, not a wall: the implementer runs with the developer's account. Work that nobody watches still waits for the sandbox of ADR-0017.

### Keeping the developer in the code

- The **card** explains the problem, the decision and the alternative that was discarded. The **pull request** explains how the change works, where the critical part is and what differs from the card. The reviewer checks that this explanation matches the code.
- The squash commit takes the **title and the body of the pull request**, so `git blame` leads to the reason for each line.
- Cards about critical code end with two or three questions that the developer answers during QA.

### Improvements left for later

- Something acceptable today that could be better becomes a Linear issue with the label **Tech debt**: what it is, its impact and how to measure the improvement.
- The developer implements a selection of them by hand, with the system in production, and an agent only reviews. They start after the observability of Phase 2 exists, so each one shows a measured before and after.

## Consequences

- The agent that writes the code is not the one that approves it, and the developer's time goes to behavior, critical changes and releases.
- Writing a good card takes work. A vague card costs more, in review rounds.
- The reviewer is also an AI agent and can miss a defect. Tests, the manual test and the release step are there for that.
- `main` can hold a change that nobody has tested by hand yet. The release is the gate.
- Any implementer can be replaced by another one, because the card and `AGENTS.md` are not tied to a tool.
