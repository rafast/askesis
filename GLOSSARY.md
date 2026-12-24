# Glossary

The language of the Askesis domain. Code, documentation and the Daimon use these terms with these meanings. When a term changes, update it here first.

## Product

| Term | Meaning |
| --- | --- |
| **Askesis** | The product: the iOS app and its server. Greek for training or practice. |
| **Daimon** | The AI agent, and the center of the product. It interprets the user's data, answers questions and makes proposals about training, recovery, goals, nutrition and wellbeing ([ADR-0023](docs/adr/0023-ios-app-around-the-daimon.md)). |
| **Prosoche** | The daily check-in. Greek for attention to oneself. |
| **Ataraxia** | The wellbeing module: stress, mood and calming practices. It is not therapy. Greek for tranquility. |
| **Demo** | A separate instance with synthetic data that anyone can try without signing in ([ADR-0025](docs/adr/0025-ios-app.md)). |

## Architecture

| Term | Meaning |
| --- | --- |
| **Module** | A part of the monolith that owns its code, its database schema and its public interface: HealthData, Prosoche, Readiness or Daimon today, and Training, Goals, Nutrition and Ataraxia as their stages start ([ADR-0013](docs/adr/0013-module-boundaries.md), [ADR-0023](docs/adr/0023-ios-app-around-the-daimon.md)). |
| **Public interface** | The only types a module exposes to other modules, such as `IReadinessModule` and its DTOs. Everything else is `internal`. |
| **Domain event** | A fact one module announces in memory for others to react to: `DailyDataIngested`, `ActivityIngested` or `CheckInSubmitted`. |
| **SharedKernel** | The small shared project with the event dispatcher interface and the `LocalDay` type. No business rules. |
| **Data erasure** | Deleting all of the user's data. Each module deletes its own data; a host command runs them all ([ADR-0014](docs/adr/0014-data-model-and-persistence.md)). |

## Readiness

| Term | Meaning |
| --- | --- |
| **Readiness** | How hard the user can train today, shown as the summary of the day. Computed every morning by the readiness engine, and again after a check-in or a new activity ([ADR-0011](docs/adr/0011-daily-readiness.md)). |
| **Readiness category** | The result of the readiness: Push, Easy or Rest. |
| **Push** | Recovery supports a hard session today. |
| **Easy** | Train lightly: low intensity or short duration. |
| **Rest** | No training today, or only gentle movement. |
| **Readiness engine** | The deterministic C# rules that compute the readiness, in the Readiness module. The LLM never changes its result. |
| **Input snapshot** | The metrics, baselines and check-in stored with each readiness, so the result can be reproduced. |
| **Rules version** | The version of the engine's rules and thresholds, stored with every readiness. |
| **Factor** | One reason that weighed in the readiness, such as "HRV 12% below your baseline". |
| **Cap** | A limit on the readiness category, such as "at most Easy" during calibration or after hard sessions. |
| **Baseline** | The user's own normal value for a metric, from a rolling window of past days. |
| **Calibration period** | The first 14 days of data, while the baseline forms. Readiness is capped at Easy. |
| **Hard session** | An activity with high intensity or load, measured by heart rate zones, reported effort or volume ([ADR-0019](docs/adr/0019-garmin-ingestion-and-session-effort.md)). Two hard sessions in 48 hours cap the day at Easy. |
| **Red flag** | A check-in answer that overrides the engine, such as chest pain or fever. Always leads to Rest. |
| **Override** | The user's record that they disagree with a readiness, and what they did instead. It does not change the readiness. |

## Data

| Term | Meaning |
| --- | --- |
| **Local day** | The calendar date on which the user woke up, in the user's time zone. Readiness, check-ins and daily metrics are keyed by it. |
| **Activity** | A recorded workout from a data source, stored in a vendor-neutral form. |
| **Activity category** | The canonical kind of activity: running, treadmill, racket, strength, cardio machine or other. |
| **Reported effort** | How hard the user says a workout was, from 0 to 10. Optional. |
| **Feel** | How the user says they felt during a workout, from 1 (very weak) to 5 (very strong). Optional, and only context. |
| **Strength set** | One set of an exercise: repetitions, weight, duration and the rest after it. |
| **Volume** | Repetitions times weight, added over the sets of a strength training. |
| **Planned workout** | The workout the user followed on the watch, with its steps. |
| **Data source** | Where wearable data comes from, such as the Garmin Personal API. One adapter per source ([ADR-0007](docs/adr/0007-wearable-data-source.md)). |
| **Canonical metric** | A vendor-neutral metric used by the domain: sleep, overnight HRV, resting heart rate, stress, energy. Each value records its source. |
| **Optional metric** | A canonical metric that only some sources provide, such as Body Battery. Nothing required depends on it. |
| **Raw payload** | The data exactly as a source returned it, kept for reprocessing. Only the latest one of each period is kept ([ADR-0020](docs/adr/0020-latest-raw-payload.md)). It can contain personal data and never leaves HealthData. |
| **Data completeness** | Which metrics arrived for a day and which are missing. |
| **Check-in** | The user's answers in Prosoche: sleep quality, energy, mood, soreness, pain and symptoms ([ADR-0018](docs/adr/0018-check-in-answers.md)). Optional, at most one per local day, editable that day; can only lower the readiness. |
| **Mood** | The check-in's answer about stress or mood, from 1 (very stressed or low) to 5 (calm and well). |
| **Soreness** | Muscle soreness from training, with its intensity and body areas. |
| **Pain** | Pain other than soreness, such as in a joint or an injury, with its intensity and body areas. Chest pain is a symptom, not a pain. |
| **Symptom** | A sign of illness from a closed list, such as fever or cough. Some symptoms are red flags. |
| **Synthetic data source** | A data source that generates fake data, used by the public demo ([ADR-0015](docs/adr/0015-api-contract-and-access.md)). |

## Agent

| Term | Meaning |
| --- | --- |
| **Tool** | A deterministic function the Daimon can call, such as `get_readiness` or `get_daily_metrics`. The LLM sees only what tools return, plus what the user writes or sends ([ADR-0012](docs/adr/0012-daimon-agent-architecture.md)). |
| **Agent loop** | The code that sends the conversation to the LLM, runs the tools it asks for and repeats until there is an answer, within fixed limits ([ADR-0024](docs/adr/0024-daimon-agent-design.md)). |
| **Proposal** | Something the Daimon suggests saving: a workout, a goal, a meal or a memory. It is saved only when the user confirms it in the app. |
| **Memory** | A short fact the Daimon remembers between conversations, such as an injury, an equipment, a preference or an allergy. The user sees, edits and deletes each one. |
| **Safety limit** | A rule in code that the LLM cannot change, such as a red flag, a cap or a topic the Daimon declines. |
| **Safety text** | A fixed text, written in code in English and Portuguese, that the Daimon repeats as written. |
| **Crisis signal** | A sign in the conversation that the user may be at risk of harming themselves. It leads to a safety text with the CVV (188), the Brazilian emotional support line. |
| **Guidance library** | A small set of curated texts on training, recovery, nutrition and wellbeing. Each one cites its source, and so does the answer that uses it. |
| **MCP server** | A read-only adapter that exposes the same tools to external AI clients. |
| **Eval scenario** | A versioned input with its expected behavior, used to test the Daimon. |

## Training, goals and nutrition

| Term | Meaning |
| --- | --- |
| **Exercise catalog** | The closed list of exercises and stretches the Daimon can use in a workout. |
| **Workout** | A list of exercises from the catalog with sets, repetitions and rest, proposed by the Daimon and kept in the app. What was done is an *activity*; what the watch guided is a *planned workout*. |
| **Goal** | Something the user wants to change, in their words, turned into a measure with a target and a date. At most three are active. Code measures the progress. |
| **Weekly review** | The Daimon's look at the week: progress of each goal and what to adjust. |
| **Body photo** | A photo the user sends to say what they want to change. The face is covered on the iPhone, and the photo is not stored by Askesis ([ADR-0027](docs/adr/0027-photos.md)). |
| **Meal** | What the user ate, described by text or photo. Its energy and nutrients are estimates that the user corrects before saving. |
| **Food table** | The source of the nutrients of a food: TACO or USDA FoodData Central. |
