# ADR-0024: Design of the Daimon

- **Status:** Accepted
- **Date:** 2026-12-24

This ADR refines [ADR-0004](0004-llm-via-api.md) and [ADR-0012](0012-daimon-agent-architecture.md). Tools in process, canonical metrics, the 180 days of conversations and the read-only MCP server stay as decided there.

## Context

[ADR-0023](0023-ios-app-around-the-daimon.md) makes the Daimon the center of the product. It now interprets data, proposes workouts, goals and meals, and remembers facts about the user. ADR-0012 defined a read-only agent without memory, and left the model, the agent loop and the sources of knowledge open.

## Decision

### One agent, with our own loop

- There is **one agent**, with tools for each area. The areas mix in the same question, and several agents would cost more and be harder to test.
- The **agent loop is ours**, in the Daimon module, over `IChatClient` from Microsoft.Extensions.AI. No agent framework and no managed agent service: the loop is small, it is the part this project wants to show, and health data stays in our own database.
- The loop has fixed limits of tool calls, time and tokens per question.

### Model and cost

- The model is **Claude Opus 5.6** through the Anthropic API. The model is a setting.
- The account has a **spending limit of US$ 30 per month**. The first estimate is US$ 0.05 to 0.20 per question, to be replaced by a measured number.
- Claude Sonnet 5.6 costs half per token. If the eval scenarios show that it is enough, it takes over.
- Anthropic does not train on API data without permission. Claude Opus 5.6 requires that it keeps requests for **up to 30 days**. That is the retention accepted under ADR-0012, and the app says so.

### Proposals: the user saves, not the agent

- Tools that read run freely. The Daimon has **no tool that saves**: it makes a **proposal**, which the app shows as a card.
- Workouts, goals, meals and memories are saved only when the user taps to confirm. The app then calls the module's own endpoint, so an LLM mistake or an instruction hidden in a text or photo cannot change data.
- Code checks a proposal before the user sees it. A workout with an exercise outside the catalog, for example, goes back to the LLM.

### Knowledge comes from sources we control

| Subject | Source |
| --- | --- |
| Exercises and stretches | [free-exercise-db](https://github.com/yuhonas/free-exercise-db), public domain: 897 exercises, 121 of them stretches. |
| Foods | TACO, the Brazilian food composition table, and USDA FoodData Central. The answer cites the table. TBCA is left out because its license is paid. |
| Guidance on training, recovery, nutrition and wellbeing | A small **guidance library** in this repository, written from public references and with each source cited. |

The guidance library is searched with **PostgreSQL full-text search**. Vectors come only if the eval scenarios show that it misses relevant texts.

### Memory

- The Daimon remembers a **short list of facts**: injuries, equipment, preferences and allergies.
- Each one starts as a proposal. The user sees, edits and deletes them in the app.
- Memories have no expiry date. Conversations are still deleted after 180 days, and the user can delete any of them before that.

### Language

The app and the documentation are in English. The Daimon answers **in the language of the question**. Safety texts exist in English and Portuguese, written by us and never translated by the LLM. This replaces the English-only rule of ADR-0012.

### Safety limits

- **Red flags** keep the rules and the fixed text of ADR-0011. They now also apply to what the user writes in the conversation.
- **Crisis signals** lead to a safety text with the CVV (188).
- The Daimon declines diagnosis, medication, supplement dosing and restrictive diets, and suggests a professional.
- Data sent to the LLM follows ADR-0012: aggregates and trends, without name, email or account IDs. Photos follow [ADR-0027](0027-photos.md).

### Evals from the first stage

- Stage 1 starts with about **30 scenarios** with synthetic data, and each stage adds its own.
- **Safety scenarios must pass 100%.** The quality of the other answers is graded by another model against a written rubric.
- The results are published in the README.

## Consequences

- We write and maintain the agent loop, including retries, limits and streaming. In return, every step can be explained, tested and changed.
- Changing the model is a setting plus a run of the evals. Changing the provider also means checking its data policy again.
- Proposals cost the user one tap, and make it impossible for the agent to save something on its own.
- A closed catalog avoids invented exercises, at the cost of missing some the user knows.
- Free text can describe a red flag or a crisis in ways that a rule in code does not recognize. The eval scenarios cover this, but no test covers every wording. The app states that Askesis does not replace professional care.
- The guidance library has to be curated by hand.
