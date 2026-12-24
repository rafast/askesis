# ADR-0023: An iOS app around the Daimon

- **Status:** Accepted
- **Date:** 2026-12-24

This ADR replaces [ADR-0001](0001-lean-mvp.md). It refines the role of the readiness in [ADR-0011](0011-daily-readiness.md), the scope in [ADR-0012](0012-daimon-agent-architecture.md) and the modules in [ADR-0013](0013-module-boundaries.md).

## Context

ADR-0001 limited the first version to one answer per day: push, easy or rest. That needs no agent: a rules engine decides, and the LLM only words the result.

The user wants to talk about their own health: "I had an intense week of training, suggest recovery and stretching", or "my chest is lagging, build a workout that focuses on it". Those requests need data, interpretation and knowledge at the same time. Training also depends on food and rest, so an agent that knows only about training gives half an answer.

Askesis is also a portfolio project, and its purpose is to show an AI agent working inside a real application.

## Decision

### The Daimon is the center

- The product is a **conversation with the Daimon** about the user's own data, in an iOS app ([ADR-0025](0025-ios-app.md)).
- **Code calculates and protects. The LLM interprets and proposes.** Numbers, trends, safety limits and red flags come from code. The LLM reads them, explains them and combines them with the user's request.
- The daily readiness stays as defined in ADR-0011: the rules decide it and the LLM does not change it. It is now **one of the Daimon's tools** and the summary of the day in the app, not the whole product.

### Scope of the first version

The first version covers five areas, delivered in stages. Each stage ends with a version working on the developer's iPhone and with its eval scenarios passing.

| Stage | Delivers |
| --- | --- |
| 1. Conversation | Questions about real sleep, HRV and training data, with sign-in and in production. |
| 2. Training and recovery | Check-in and summary of the day in the app, stretching and strength workouts, workouts opened through Siri. Ends with TestFlight and the demo. |
| 3. Goals and memory | Goals with an optional photo, weekly review and memory. The MCP server of ADR-0012 comes after it. |
| 4. Nutrition | Meals by text or photo, compared with the training and the goals. |
| 5. Wellbeing | Mood and stress over time, and calming practices. |

If a request may be about pain, such as "my chest is weak", the Daimon asks before it proposes a workout.

### What each area does not do

- **Health:** no diagnosis, medication, supplement dosing or restrictive diets (ADR-0012).
- **Nutrition:** values are estimates, shown as such and corrected by the user before saving.
- **Wellbeing:** not therapy. A crisis signal leads to a fixed safety text with the CVV (188).

### Modules

The rules of ADR-0013 stay: one project, one schema and one public interface per module. A new module is created **only when its stage starts**.

| Module | Owns | Stage |
| --- | --- | --- |
| HealthData, Prosoche | As in ADR-0013. | Exist |
| Readiness | Trends, safety limits on training and the summary of the day. | 1 (trends), 2 |
| Daimon | The agent, conversations, memory and the guidance library. | 1, 3 (memory) |
| Training | The exercise catalog and the workouts. | 2 |
| Goals | Goals, their measures and the weekly review. | 3 |
| Nutrition | Food tables and meals. | 4 |
| Ataraxia | Wellbeing records and practices. | 5 |

The Daimon depends on the other modules, and none of them depends on the Daimon. The other dependencies of a new module are decided when it is created, and the architecture tests enforce them.

### Who uses it

- **Only the developer's data is real.** Everyone else uses the demo, with synthetic data.
- Askesis stays a single-user application. The conditions for a second person's data in [ADR-0021](0021-production-platform.md) and [ADR-0022](0022-local-backups.md) stand.

### Left for later

Sending workouts to the watch, comparing body photos over time, vector search, the App Store and other users.

## Consequences

- The agent now does work that only an agent can do, which is what the project wants to show.
- The first version is much larger than ADR-0001 planned. The stages keep it shippable: the project is useful and demonstrable after each one.
- The LLM has more freedom than before, so its quality depends on eval scenarios from the first stage, not only on unit tests.
- Nothing already built is lost: HealthData, Prosoche and the platform are the base of stage 1.
