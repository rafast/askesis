# Askesis

> *Askesis* (ἄσκησις) — Greek for "training" or "practice". The Stoics used it for the daily exercises that shape who you are.

Askesis is an AI agent that supports long-term behavior change for longevity, physical health and mental health. It reads recovery data from a wearable, runs a short daily check-in and recommends the day's training: push, go easy or rest.

## Status

Phase 0 — Foundation. See the [roadmap](docs/architecture.md#roadmap).

## Naming

| Name | Meaning | Role |
| --- | --- | --- |
| **Askesis** | training, practice | The app |
| **Daimon** | the inner guide (Marcus Aurelius) | The AI agent |
| **Prosoche** | attention to oneself | Daily check-in |
| **Ataraxia** | tranquility | Mental health module (future) |

## Architecture at a glance

- **Backend:** .NET (API, agent, ingestion worker)
- **Frontend:** React + TypeScript
- **Database:** PostgreSQL
- **LLM:** external API behind a provider interface (local models optional)
- **Infrastructure:** self-hosted homelab — k3s, GitOps, Cloudflare Tunnel, Tailscale
- **Security:** gitleaks, SAST, Trivy, SBOM (Syft), signed images (cosign), DAST (OWASP ZAP)
- **Observability:** Prometheus, Grafana, Loki

Details in [docs/architecture.md](docs/architecture.md) and the [ADRs](docs/adr/).

## Repository layout

```
askesis/
├── docs/            Architecture and decision records (ADRs)
├── src/
│   ├── backend/     .NET solution (API, Daimon agent, ingestion)
│   └── frontend/    React app
├── tests/           Cross-cutting and end-to-end tests
├── infra/
│   ├── k8s/         Kubernetes manifests (base + staging/production overlays)
│   ├── ansible/     Server provisioning and hardening
│   └── docker/      Container build files
├── scripts/         Developer scripts
└── .github/         CI workflows
```

## Disclaimer

Askesis is a personal project and does not provide medical advice.
