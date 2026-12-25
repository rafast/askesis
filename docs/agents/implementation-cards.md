# Implementation cards

A card is a Linear issue written so that an implementer agent can turn it into **one small pull request** without asking about decisions ([ADR-0028](../adr/0028-implementer-reviewer-and-qa.md)). Outline issues are split into cards when their turn comes, because each card depends on how the previous one ended.

## Before writing

Read the code the card changes. Every name, path, setting and message in the card must exist, and every fact about an external system must come from its documentation, with the link in the card.

## Sections

| Section | Holds |
| --- | --- |
| First lines | Stage, expected size, who merges (**by the developer** for the critical changes listed in ADR-0028) and the pull request title. |
| **Problem** | What is wrong or missing today, for whom. |
| **Decision** | What was decided, the ADR behind it, the alternative that was discarded and the limits accepted. |
| **Read first** | The files, ADRs and external pages that matter for this change. |
| **Contract** | Inputs, outputs, settings, errors and names, exact enough to write the tests from them. |
| **Scope** | The files to change, and what is left for another card. |
| **Rules for this change** | Only the constraints that `AGENTS.md` does not already state. |
| **Acceptance criteria** | A checklist, each item covered by an automated test. Says which existing tests may change, and how. |
| **Verification** | The commands to run. |
| **Stop and ask when** | The situations in which the implementer must not decide alone. |
| **Manual test (QA)** | Numbered steps with the expected result, for the developer. |
| **Understand this one** | Only for critical code: why it is critical, and two or three questions for the developer. |

## Ready to hand over

- Someone who never saw this conversation could implement it.
- It fits in one pull request of up to about 400 changed lines.
- No decision is left open.
- It needs no secret and no real health data.
