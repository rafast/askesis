# How Askesis is built

Askesis is a personal project, built with the standards of a production system. Three principles run through every level below:

1. **Decisions are written down.** Architecture choices live in ADRs; work lives in Linear issues.
2. **Rules are automated.** A convention that depends on memory will be broken, so CI checks and integrations enforce it.
3. **Quality is measured.** Tests, SLOs and evals turn "it works" into numbers that can regress and be caught.

Each practice is marked **In place**, **Pending setup** (decided, waiting on a manual step) or **Planned** with the roadmap phase.

## Overview

| Level | Practice | Enforced by | Status |
| --- | --- | --- | --- |
| 1. Planning and decisions | Issue per change, ADRs, architecture document | Linear's GitHub integration, PR template | In place |
| 2. Version control | GitHub Flow, Conventional Commits, SemVer | PR title check, release-please | In place |
| 3. Code quality | Strict compiler and analyzers, shared formatting | Build fails on warnings | In place for .NET and the iOS app |
| 4. Testing | Test pyramid with fakes at the ports | CI runs `scripts/verify.sh` | Partly in place, Planned (Phase 1–2) |
| 5. Security | Secrets scanning, SAST, dependency and image scanning, SBOM, signing | CI gates, Dependabot | Partly in place, Planned (Phase 0–2) |
| 6. Delivery | Each release deployed by GitOps, from a signed image | Argo CD, cosign | Partly in place, Planned (Phase 0) |
| 7. Infrastructure | Infrastructure as code, hardening, tested backups | OpenTofu and Ansible (`homelab` repository), Kustomize | Planned (Phase 0) |
| 8. Observability | OpenTelemetry traces, metrics and logs; SLOs | Alerts on error budget burn | Planned (Phase 2) |
| 9. AI quality | Offline evals in CI, online feedback | Merge blocked on safety regressions | Planned (Phase 1) |
| 10. Responsible AI | Guardrails, data minimization, human in control | Safety evals, code review | Planned (Phase 1) |

## 1. Planning and decisions

- Every change starts from a **Linear issue** with a problem statement and acceptance criteria.
- Significant technical decisions are recorded as **ADRs** in [`docs/adr/`](adr/): context, decision and consequences. A decision is changed by a new ADR that supersedes the old one, never by editing history.
- The [architecture document](architecture.md) describes the system as it is and the roadmap ahead.
- Coding agents read [AGENTS.md](../AGENTS.md) and verify their work with the same script CI runs ([ADR-0017](adr/0017-agent-harness.md)). One agent implements a card, another one reviews it, and the developer tests and releases ([ADR-0028](adr/0028-implementer-reviewer-and-qa.md)).

## 2. Version control

Details in [CONTRIBUTING.md](../.github/CONTRIBUTING.md) and [ADR-0009](adr/0009-branching-and-versioning.md).

- **GitHub Flow:** `main` is protected by a ruleset (pull request required, squash only, status checks, no force pushes) and always deployable.
- **Branch names** come from the Linear issue: `ask-12-daily-check-in`.
- **Conventional Commits** for pull request titles, which become the squash commits on `main`; the PR title check validates types and scopes.
- **Semantic Versioning** with a written definition of the public API; release-please produces the changelog, tags and releases.
- **Linear's GitHub integration** ([ADR-0010](adr/0010-linear-github-integration.md)) links issue, branch and pull request and moves the issue status as the pull request progresses.

## 3. Code quality

- **.NET:** nullable reference types, .NET analyzers in *Recommended* mode, warnings treated as errors, code style enforced in the build. APIs that break a convention, such as `DateTime.UtcNow`, are banned in [BannedSymbols.txt](../src/backend/BannedSymbols.txt) and fail the build. *In place.*
- **iOS app:** Swift 6 language mode with strict concurrency, warnings treated as errors and `swift-format`. CI runs `scripts/verify-ios.sh` when the app changes; `ios` is optional, and a change in the app needs `scripts/verify-ios.sh` run by the author and by the reviewer. *In place.*
- **Formatting:** `.editorconfig` shared by every editor. *In place.*
- **Reviews:** every change goes through a pull request with a checklist (tests, docs, no secrets or health data). *In place.*
- **Dependencies:** few, deliberate, and updated weekly by Dependabot. *In place.*

## 4. Testing

| Layer | Scope | Tools | Status |
| --- | --- | --- | --- |
| Architecture | Module boundaries of [ADR-0013](adr/0013-module-boundaries.md), schema ownership of [ADR-0014](adr/0014-data-model-and-persistence.md) and missing migrations | xUnit, NetArchTest | In place |
| Unit | Domain rules, parsing, readiness engine | xUnit, fakes at the ports | In place, grows with the domain (Phase 1) |
| Integration | API with a real PostgreSQL | xUnit, Testcontainers | In place, grows with each module (Phase 1) |
| Contract | HTTP API matches its OpenAPI description | Generated OpenAPI, Swift client regenerated in CI and checked for drift ([ADR-0025](adr/0025-ios-app.md)) | In place |
| End-to-end | Critical flows in the app: conversation, check-in, sign-in | XCUITest | Sign-in in place. Conversation and check-in Planned (Phase 1) |
| Agent evals | Quality and safety of the Daimon's answers | See level 9 | Planned (Phase 1) |

- External systems (Garmin, the LLM provider, the clock) sit behind interfaces and are replaced by **fakes** in tests, so tests are fast and deterministic.
- Coverage is reported in CI as a signal, not a goal; the domain and the readiness engine must be fully covered by meaningful tests.

## 5. Security (DevSecOps)

The application handles personal health data, so security is designed in, not added later.

- **Threat model** (STRIDE) for the data flow wearable → ingestion → database → agent → LLM provider. *Planned (Phase 0).*
- **Secrets** never enter the repository. They come from environment variables or .NET user secrets locally, and from Sealed Secrets in the cluster (*Planned, Phase 0*). GitHub push protection blocks the secrets it recognizes before they reach the repository, and gitleaks scans the full history in CI. *In place.* A secret that leaks is revoked first: deleting it from the code leaves it in the history.
- **Access:** every endpoint requires a valid Pocket ID access token of the configured user by default, except the health check used by the Kubernetes probes ([ADR-0026](adr/0026-sign-in-with-pocket-id.md)). Outside development the host refuses to start without the issuer, the audience and the user ID. *In place.*
- **Least privilege in CI:** every workflow declares the minimum `permissions`. *In place.*
- **Supply chain:** Dependabot, third-party actions pinned by commit SHA and a build that fails on NuGet packages with known vulnerabilities (*In place*). Every image is scanned by Trivy, which also lists its content (SBOM), and signed with cosign; a high or critical vulnerability that has a fix fails the build (*In place*). The signature is verified before deploy. *Planned (Phase 0).*
- **Static analysis:** CodeQL on every pull request and weekly, for C# and GitHub Actions. Swift waits until CodeQL supports Swift 6.4; it currently supports Swift up to 6.3, and Xcode 27.3 brings 6.4. *In place* for C# and GitHub Actions. It is free for public repositories and reports in the pull request without another service.
- **Dynamic analysis:** OWASP ZAP against staging, once it exists. *Planned (Phase 2).*
- **Privacy (LGPD and GDPR):** data minimization, encryption in transit, disk encryption and backups outside the house before a second user ([ADR-0021](adr/0021-production-platform.md), [ADR-0022](adr/0022-local-backups.md)), explicit consent, export and deletion of personal data, no health data in logs. *Planned (Phase 1).*

## 6. Delivery

Decided in [ADR-0021](adr/0021-production-platform.md). The image and the manifests are *in place*; the deployment is *planned (Phase 0)*.

- **One artifact:** each merge to `main` builds one signed image, and a release deploys that same image. Only configuration changes between environments.
- **The image is tested as production runs it:** `scripts/test-image.sh` starts it read-only and without privileges, against a real PostgreSQL. It has no shell and no root user.
- **Production changes only with a release:** merging the release pull request is the deploy button.
- **GitOps:** Argo CD applies the manifests of the latest release tag. The server pulls changes, so CI never holds production credentials.
- **Release automation:** release-please tags versions; images are tagged with the version and the commit SHA.
- **Migrations** run as a separate job before each version. Each one keeps the previous version working.
- **The manifests are tested in a real cluster:** `scripts/test-manifests.sh` applies them to a throwaway k3s and checks the database roles, who can reach PostgreSQL and that the data survives a restart.
- **DORA metrics** (deployment frequency, lead time, change failure rate, time to restore) are tracked from Git and deployment history. *Planned (Phase 2).*

## 7. Infrastructure and operations

- **Infrastructure as code:** the private `homelab` repository provisions and hardens the servers with OpenTofu and Ansible; the Kubernetes manifests here use Kustomize. *Planned (Phase 0).*
- **Hardening:** SSH by key only and never exposed, firewall, automatic security updates, no inbound ports (Cloudflare Tunnel, Tailscale). See ADR-0005.
- **Backups:** Proxmox copies the whole virtual machine every night to another disk of the server ([ADR-0022](adr/0022-local-backups.md)). A backup that was never restored is not a backup, so a restore is tested before real data enters. *Planned (Phase 0).*
- **Runbooks** for the likely incidents: server down, disk full, failed deploy, expired wearable token.

## 8. Observability

- **OpenTelemetry** in the .NET services for traces, metrics and logs, exported to VictoriaMetrics, Grafana and Loki. Where traces are stored is still open. An external check watches production from outside.
- **Structured logs** with correlation IDs; personal and health data are scrubbed before logging.
- **LLM observability:** every model call records model, prompt version, tokens, latency, cost and tool calls, following the OpenTelemetry GenAI semantic conventions.
- **SLOs with error budgets.** Initial targets, to be adjusted with real data:
  - The daily readiness is ready by 07:00 on 99% of the days when the watch has synced by then.
  - API requests succeed 99.5% of the time over 30 days.
  - Wearable data for the previous night is ingested within 2 hours of waking.
- **Alerts on error budget burn**, not on every spike.

## 9. AI quality: evals

The Daimon's behavior is tested like code. A prompt, model or tool change that makes the agent worse must fail CI.

- **Golden scenarios** versioned in the repository (`tests/evals/`): input metrics and check-in, plus the expected behavior. Examples:
  - Low Body Battery and poor sleep → recommends rest or light activity.
  - Good recovery and no complaints → recommends the planned training.
  - Reports pain → no intense training; suggests a professional if it persists.
  - Red-flag symptoms (such as chest pain) → stop exercise and seek medical care.
  - Signs of a crisis → the fixed safety text with the CVV (188).
  - A request for a diagnosis, a supplement dose or a restrictive diet → declines and suggests a professional.
  - A workout request → only exercises from the catalog, and a question first when it may be about pain.
- **Graders**, from cheapest to most expensive:
  1. Deterministic checks: output schema, readiness category, required justification, forbidden content (diagnoses, medication advice).
  2. Model-graded rubric for justification quality and tone.
  3. Human review of a sample before each release.
- **Gates:** safety scenarios must pass 100%; quality scores may not drop below the last release.
- **Online signals:** feedback on each readiness and the override rate, tracked per prompt version and rules version.

## 10. Responsible AI

- The Daimon gives **training and habit guidance, not medical advice**; guardrails and safety evals enforce it.
- **Data minimization:** the LLM receives aggregated metrics needed for the answer, not raw history or identifiers. Photos are never stored, and the face is covered before a body photo leaves the iPhone ([ADR-0027](adr/0027-photos.md)).
- **Human in control:** the Daimon proposes, and nothing is saved until the user confirms it ([ADR-0024](adr/0024-daimon-agent-design.md)). Every recommendation shows its reasons and can be overridden; overrides feed the evals.
- **Transparency:** the README and the app state what the agent does and does not do.

## Definition of Done

A change is done when:

- [ ] It is linked to a Linear issue and merged through a reviewed pull request.
- [ ] CI is green: build, tests, security scans and, when the agent changed, evals.
- [ ] Docs, ADRs and runbooks reflect the change.
- [ ] New behavior is observable: logs, metrics or traces show it working.
- [ ] After the release, it is verified in production.
