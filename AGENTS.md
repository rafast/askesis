# AGENTS.md

Askesis is an AI agent for behavior change. It reads wearable recovery data, runs a short daily check-in and recommends the day's training: Push, Easy or Rest. Modular .NET 10 monolith, React + TypeScript PWA, PostgreSQL, one user.

## Read first

- **Domain terms:** [GLOSSARY.md](GLOSSARY.md). Use its terms in code, tests, issues and pull requests. A new term goes into the glossary first.
- **Decisions:** the ADRs in [docs/adr/](docs/adr/) for the area you change. When your change contradicts an ADR, stop and raise it: decisions change through a new ADR.
- **Quality bar:** [docs/engineering-standards.md](docs/engineering-standards.md).
- **Issue tracker and domain docs for skills:** [docs/agents/](docs/agents/).

## Workflow

1. Every change starts from a Linear issue in team `ASK` ([issue tracker](docs/agents/issue-tracker.md)).
2. Branch from an up-to-date `main` with the issue's Linear branch name, such as `ask-12-daily-check-in`.
3. The pull request title follows Conventional Commits with a type and scope from [pr-title.yml](.github/workflows/pr-title.yml). The body follows the template and keeps `Closes ASK-<n>`. Pull requests are squash merged.
4. Commits use the developer's Git identity and keep your `Co-Authored-By` trailer.
5. Push and open pull requests when the developer asks.
6. Repository artifacts (code, docs, commits, issues, pull requests) are in English.

## Domain invariants

From [ADR-0011](docs/adr/0011-daily-readiness.md) and [ADR-0012](docs/adr/0012-daimon-agent-architecture.md):

- The readiness engine decides the category and its factors. The LLM explains them and adds no reasons of its own.
- The check-in can only lower the category.
- Missing data, the calibration period and two hard sessions in 48 hours cap the day at Easy.
- Red-flag rules and their safety text are fixed in code, and the Daimon repeats that text as written.
- The Daimon sees data only through its tools, which return aggregates without personal identifiers.
- The Daimon declines diagnosis, medication, supplement dosing and restrictive diets, and suggests a professional.

## Module boundaries

From [ADR-0013](docs/adr/0013-module-boundaries.md) and [ADR-0014](docs/adr/0014-data-model-and-persistence.md):

- Modules: HealthData, Prosoche, Readiness, Daimon. Dependencies flow HealthData and Prosoche → Readiness → Daimon.
- A module reaches another only through its public interface. Everything else is `internal`.
- Each module owns one schema and one DbContext. Other modules' data is referenced by ID and read through their interface.
- Daily data is keyed by `LocalDay`; instants are UTC; the current time comes from `TimeProvider`.
- New identifiers come from `Guid.CreateVersion7()`.

## Done means verified

- Run `scripts/verify.sh --fast` while you work and `scripts/verify.sh` before you finish, and report its output.
- When the Dockerfile or the way the host starts changes, also build the image and run `scripts/test-image.sh`.
- When the manifests in `infra/k8s` or the migrations change, also build the image and run `scripts/test-manifests.sh`.
- When an architecture test fails, its message says how to fix the code: fix the code. Architecture rules change only through a new ADR.
- Tests stay as strict as you found them: make failing tests pass by fixing the code.

## Data and secrets

- Real health data stays out of the repository, logs, fixtures and eval scenarios. Tests use synthetic data.
- Secrets (Garmin and Linear keys, tokens) come from the environment or .NET user secrets and stay out of commits and chat.
