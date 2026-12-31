# Askesis

<img src="docs/images/app-icon.png" alt="The Askesis app icon: four gold discs, like the growth rings of a tree, on olive" width="128">

> *Askesis* (ἄσκησις) — Greek for "training" or "practice". The Stoics used it for the daily exercises that shape who you are.

Askesis is an iOS app built around an AI agent, the Daimon, that supports long-term behavior change for longevity, physical health and mental health. The Daimon reads sleep, recovery and training data from a wearable, answers questions about it and helps with training, recovery, goals, nutrition and wellbeing. Code calculates and sets the safety limits; the LLM interprets and proposes.

## Status

Phase 0 — Foundation, almost done. The agent and the iOS app are designed and not built yet. See the [roadmap](docs/architecture.md#roadmap).

## Naming

| Name | Meaning | Role |
| --- | --- | --- |
| **Askesis** | training, practice | The app |
| **Daimon** | the inner guide (Marcus Aurelius) | The AI agent |
| **Prosoche** | attention to oneself | Daily check-in |
| **Ataraxia** | tranquility | Wellbeing module (future) |

## Architecture at a glance

- **Backend:** .NET (API, agent, ingestion worker)
- **App:** SwiftUI for iOS 27, with a client generated from the OpenAPI document
- **Database:** PostgreSQL
- **LLM:** Claude through the Anthropic API, behind a provider interface
- **Infrastructure:** self-hosted homelab — Proxmox VE, k3s, GitOps (Argo CD), Cloudflare Tunnel, Tailscale
- **Security:** gitleaks, CodeQL, image scan and SBOM (Trivy), signed images (cosign), DAST (OWASP ZAP)
- **Observability:** VictoriaMetrics, Grafana, Loki

Details in [docs/architecture.md](docs/architecture.md), the [ADRs](docs/adr/) and the [glossary](GLOSSARY.md).

## How this project is built

The engineering standards, from versioning to observability and agent evals, are in [docs/engineering-standards.md](docs/engineering-standards.md).

Askesis is built with coding agents. Their instructions live in [AGENTS.md](AGENTS.md), and the rules they must follow are checked by the build and CI ([ADR-0017](docs/adr/0017-agent-harness.md)). One agent implements, another reviews, and the developer tests and releases ([ADR-0028](docs/adr/0028-implementer-reviewer-and-qa.md)).

## Getting started

Requires the .NET 10 SDK, Docker, `jq`, Xcode 27 and the GitHub CLI.

```bash
git clone https://github.com/rafast/askesis.git
cd askesis
scripts/verify.sh
docker compose up -d --wait
dotnet run --project src/backend/Askesis.Host
```

`scripts/verify.sh` builds the solution and runs every check CI runs. `docker compose` starts a local PostgreSQL, and the host creates the tables when it starts in development. The host listens on `http://localhost:5080`, with its health at `/health` and, in development, the OpenAPI document at `/openapi/v1.json`.

To run the app, start Pocket ID with `scripts/pocket-id.sh` and the API with `scripts/run-host.sh`, open `src/ios/Askesis.xcodeproj` in Xcode, choose the iPhone 18 Pro simulator and press Run. Signing in needs Pocket ID, and the home screen needs the API. `scripts/pocket-id.sh link` gives the code of the test user: it is the last part of the link, after the last `/`. `scripts/verify-ios.sh` checks the formatting, builds the app and runs its tests.

To install the app on an iPhone, create `src/ios/Config/Local.xcconfig` with the line `DEVELOPMENT_TEAM = <team ID>`, instead of choosing the team in Xcode.

### Settings

Outside development, the host does not start without the connection string, the Access issuer, the Access audience and the Access user ID. In environment variables, write `:` as `__`, such as `Access__Audience`.

| Setting | Meaning |
| --- | --- |
| `ConnectionStrings:Askesis` | PostgreSQL connection string. |
| `User:TimeZone` | The user's IANA time zone. Default: `America/Sao_Paulo`. |
| `Access:Issuer` | Address of Pocket ID, such as `https://id.example.com`. |
| `Access:Audience` | Resource URI of the Askesis API in Pocket ID. |
| `Access:UserId` | ID of the only Pocket ID user who may use the API: a UUID in lowercase with hyphens. |
| `Access:Disabled` | Turns the Access check off. Works only in development. |
| `Garmin:ApiKey` | Key of the Garmin Personal API. Without it the ingestion is off. |
| `Database:MigrateOnStartup` | Applies the pending migrations when the host starts. Default: off, on in development. In production, `migrate` does it in a separate run. |

### Signing in locally

Development uses Pocket ID at `http://localhost:1411`. `scripts/pocket-id.sh` starts it and configures the users, the iOS client and the API. `Access:Disabled` stays on, so the host still accepts a request without a token until you turn the check on:

```bash
scripts/pocket-id.sh
Access__Disabled=false scripts/run-host.sh
```

`scripts/pocket-id.sh token` prints an access token for `tester`. `scripts/pocket-id.sh token other` does the same for the other user, who gets `403`. `scripts/pocket-id.sh link` prints a one-time sign-in link. `scripts/pocket-id.sh stop` stops Pocket ID and keeps its data.

`docker compose down --volumes` also deletes the health data in the local database.

### Your own Garmin data

Create a key for the [Garmin Personal API](https://developer.garmin.com/gc-developer-program/personal/personal-api/) and store it in the macOS Keychain as `askesis-garmin-api-key`. This starts the host with it, and the key never shows up in the shell history:

```bash
Garmin__ApiKey="$(security find-generic-password -s askesis-garmin-api-key -w)" dotnet run --project src/backend/Askesis.Host
```

The first run imports one year in the background, at one request per second. It can be stopped at any time and continues on the next start. The data stays in the local PostgreSQL.

### Container image

Every merge to `main` publishes `ghcr.io/rafast/askesis`, tagged with the commit and, for a release, with the version. To build and test it locally:

```bash
docker build -f infra/docker/Dockerfile -t askesis .
scripts/test-image.sh askesis
```

The image listens on port 8080. With the argument `migrate` it applies the pending migrations and exits.

The images are signed by the workflow that builds them. This checks a signature:

```bash
cosign verify ghcr.io/rafast/askesis:<tag> \
  --certificate-identity https://github.com/rafast/askesis/.github/workflows/image.yml@refs/heads/main \
  --certificate-oidc-issuer https://token.actions.githubusercontent.com
```

## Contributing

Branch names, commit messages, versioning and pull request rules are in [CONTRIBUTING.md](.github/CONTRIBUTING.md).

## Repository layout

```
askesis/
├── src/
│   ├── backend/        .NET solution (API, Daimon agent, ingestion)
│   └── ios/            SwiftUI app
├── tests/              Cross-cutting and end-to-end tests
├── infra/
│   ├── k8s/            Kubernetes manifests (Kustomize)
│   └── docker/         Container build files
├── docs/               Architecture, engineering standards, ADRs and agent docs
├── scripts/            Helper scripts
├── .github/            CI workflows, release automation, templates, CONTRIBUTING
├── compose.yml         Local PostgreSQL, and Pocket ID for development
├── AGENTS.md           Instructions for coding agents (CLAUDE.md points to it)
├── DESIGN.md           Visual identity of the app
└── GLOSSARY.md         Domain language
```

## Disclaimer

Askesis is a personal project and does not provide medical advice.
