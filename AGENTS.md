# AGENTS.md

Askesis is an iOS app around an AI agent, the Daimon, that interprets the user's own health data and helps with training, recovery, goals, nutrition and wellbeing. Modular .NET 10 monolith, SwiftUI app, PostgreSQL, one user.

## Read first

- **Domain terms:** [GLOSSARY.md](GLOSSARY.md). Use its terms in code, tests, issues and pull requests. A new term goes into the glossary first.
- **Decisions:** the ADRs in [docs/adr/](docs/adr/) for the area you change. When your change contradicts an ADR, stop and raise it: decisions change through a new ADR.
- **Quality bar:** [docs/engineering-standards.md](docs/engineering-standards.md).
- **Backend code:** [src/backend/AGENTS.md](src/backend/AGENTS.md), before you change anything in `src/backend`.
- **iOS app:** [src/ios/AGENTS.md](src/ios/AGENTS.md), before you change anything in `src/ios`.
- **Look and wording of the app:** [DESIGN.md](DESIGN.md), before you create or change a screen.
- **Issue tracker and domain docs for skills:** [docs/agents/](docs/agents/).

## Workflow

1. Every change starts from a Linear issue in team `ASK` ([issue tracker](docs/agents/issue-tracker.md)).
2. Branch from an up-to-date `main` with the issue's Linear branch name, such as `ask-12-daily-check-in`.
3. The pull request title follows Conventional Commits with a type and scope from [pr-title.yml](.github/workflows/pr-title.yml). The body follows the template and keeps `Closes ASK-<n>`. Pull requests are squash merged.
4. Commits use the developer's Git identity and keep your `Co-Authored-By` trailer.
5. Push and open pull requests when the developer asks. The body of the pull request becomes the commit message on `main`, so remove the template's comments. GitHub adds the `Co-Authored-By` trailers of the commits.
6. Repository artifacts (code, docs, commits, issues, pull requests) are in English.

## Implementing a card

When the developer hands you a Linear card to implement ([ADR-0028](docs/adr/0028-implementer-reviewer-and-qa.md)):

- The card is the request to create the branch, push it and open **one** pull request. The merge belongs to the developer or to the pipeline.
- Read the whole card before anything else. In Orca, `orca linear issue --current --full --json` prints it. When you cannot read it, ask the developer to paste it.
- Show a short plan, with the files you will change and the tests you will write, and wait for the developer's approval before you write code.
- Work in your own clone, with its own database ([CONTRIBUTING](.github/CONTRIBUTING.md#a-second-clone-for-an-implementer-agent)). Use synthetic data only, and leave the Keychain, Garmin and the developer's database alone.
- Run the host with `scripts/run-host.sh`, which uses the database of your folder.
- Change only what the card's scope lists. Something else worth fixing goes into the pull request's notes.
- Stop and ask when the card, an ADR and the code disagree, or when a decision is missing.
- Change an existing test only as the card allows.
- In the pull request, explain how the change works, why, where the critical part is and what differs from the card.

To write a card, follow the [card template](docs/agents/implementation-cards.md).

## Domain invariants

From [ADR-0011](docs/adr/0011-daily-readiness.md), [ADR-0012](docs/adr/0012-daimon-agent-architecture.md), [ADR-0024](docs/adr/0024-daimon-agent-design.md) and [ADR-0027](docs/adr/0027-photos.md):

- Code calculates and protects; the LLM interprets and proposes.
- The Daimon makes proposals, and only the user's confirmation in the app saves them. Its tools read.
- The readiness engine decides the category and its factors. The LLM explains them and adds no reasons of its own.
- The check-in can only lower the category.
- Missing data, the calibration period and two hard sessions in 48 hours cap the day at Easy.
- Red-flag and crisis rules and their safety texts are fixed in code, in English and Portuguese, and the Daimon repeats the text as written.
- Exercises come from the catalog, nutrients from the food tables and guidance from the library, with its source cited.
- The Daimon sees data only through its tools, which return aggregates without personal identifiers, and through what the user writes or sends.
- Photos stay in memory during the analysis and are never stored. The app covers the face before a body photo leaves the iPhone.
- The Daimon declines diagnosis, medication, supplement dosing and restrictive diets, and suggests a professional.

## Module boundaries

From [ADR-0013](docs/adr/0013-module-boundaries.md), [ADR-0014](docs/adr/0014-data-model-and-persistence.md) and [ADR-0023](docs/adr/0023-ios-app-around-the-daimon.md):

- Modules: HealthData, Prosoche, Readiness, Daimon. Dependencies flow HealthData and Prosoche → Readiness → Daimon.
- Training, Goals, Nutrition and Ataraxia are created when their stage starts. The Daimon may depend on them, and they never depend on the Daimon.
- A module reaches another only through its public interface. Everything else is `internal`.
- Each module owns one schema and one DbContext. Other modules' data is referenced by ID and read through their interface.
- Daily data is keyed by `LocalDay`; instants are UTC; the current time comes from `TimeProvider`.
- New identifiers come from `Guid.CreateVersion7()`.

## Done means verified

- Run `scripts/verify.sh --fast` while you work and `scripts/verify.sh` before you finish, and report its output.
- When `src/ios` changes, run `scripts/verify-ios.sh`.
- When the Dockerfile or the way the host starts changes, also build the image and run `scripts/test-image.sh`.
- When the manifests in `infra/k8s` or the migrations change, also build the image and run `scripts/test-manifests.sh`.
- When an architecture test fails, its message says how to fix the code: fix the code. Architecture rules change only through a new ADR.
- Tests stay as strict as you found them: make failing tests pass by fixing the code.

## Data and secrets

- Real health data stays out of the repository, logs, fixtures and eval scenarios. Tests use synthetic data.
- Secrets (Anthropic, Garmin and Linear keys, tokens) come from the environment or .NET user secrets and stay out of commits and chat.
