# Glossary

The language of the Askesis domain. Code, documentation and the Daimon use these terms with these meanings. When a term changes, update it here first.

## Product

| Term | Meaning |
| --- | --- |
| **Askesis** | The app. Greek for training or practice. |
| **Daimon** | The AI agent. It explains the readiness and answers questions about the user's own data. |
| **Prosoche** | The daily check-in. Greek for attention to oneself. |
| **Ataraxia** | The future mental health module. |

## Architecture

| Term | Meaning |
| --- | --- |
| **Module** | A part of the monolith that owns its code, its database schema and its public interface: HealthData, Prosoche, Readiness or Daimon ([ADR-0013](docs/adr/0013-module-boundaries.md)). |
| **Public interface** | The only types a module exposes to other modules, such as `IReadinessModule` and its DTOs. Everything else is `internal`. |
| **Domain event** | A fact one module announces in memory for others to react to: `DailyDataIngested`, `ActivityIngested` or `CheckInSubmitted`. |
| **SharedKernel** | The small shared project with the event dispatcher interface and the `LocalDay` type. No business rules. |
| **Data erasure** | Deleting all of the user's data. Each module deletes its own data; a host command runs them all ([ADR-0014](docs/adr/0014-data-model-and-persistence.md)). |

## Readiness

| Term | Meaning |
| --- | --- |
| **Readiness** | How hard the user can train today. Computed every morning by the readiness engine, and again after a check-in or a new activity ([ADR-0011](docs/adr/0011-daily-readiness.md)). |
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
| **Tool** | A deterministic function the Daimon can call, such as `get_readiness` or `get_daily_metrics`. The LLM sees only what tools return ([ADR-0012](docs/adr/0012-daimon-agent-architecture.md)). |
| **MCP server** | A read-only adapter that exposes the same tools to external AI clients. |
| **Eval scenario** | A versioned input with its expected behavior, used to test the Daimon in CI. |
