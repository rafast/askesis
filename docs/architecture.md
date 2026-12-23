# Architecture

The full, living architecture document is kept here:
https://claude.ai/artifact/8LLSfTyjTibyB4sXWwW7op

## Summary

- **MVP:** Daimon reads sleep, Body Battery, stress, resting heart rate, HRV and activities, runs an optional daily check-in (Prosoche) and recommends the day's readiness: push, easy or rest. The user can also ask the Daimon about their own data. Guardrails: no medical advice.
- **Readiness:** a deterministic rules engine decides and the LLM explains, with a personal baseline, conservative caps and fixed red-flag rules ([ADR-0011](adr/0011-daily-readiness.md)).
- **Check-in:** six questions answered with scales and closed lists, no free text ([ADR-0018](adr/0018-check-in-answers.md)).
- **Agent:** the Daimon uses deterministic tools in process; a read-only MCP server exposes the same tools to external AI clients over Tailscale. The domain uses vendor-neutral canonical metrics ([ADR-0012](adr/0012-daimon-agent-architecture.md)).
- **Application:** modular .NET monolith + React frontend (installable as a PWA), PostgreSQL, LLM through Microsoft.Extensions.AI, wearable data behind a data-source interface. The product is in English.
- **Modules:** HealthData, Prosoche, Readiness and Daimon, each with a public interface, in-memory events between them and one deployable process ([ADR-0013](adr/0013-module-boundaries.md)).
- **Data:** one PostgreSQL database with a schema per module and no cross-schema joins, data keyed by local day, append-only readiness with input snapshots, per-module data erasure ([ADR-0014](adr/0014-data-model-and-persistence.md)).
- **API and access:** REST with generated OpenAPI and a generated TypeScript client, SSE for the Daimon's replies, Cloudflare Access with JWT validation in production, a separate public demo with synthetic data ([ADR-0015](adr/0015-api-contract-and-access.md)).
- **Domain language:** [GLOSSARY.md](../GLOSSARY.md).
- **Wearable data:** Garmin Connect Personal API, pulled by the ingestion worker: last night's data every morning until it arrives, new activities every hour, and one year of history on the first import ([ADR-0008](adr/0008-garmin-personal-api.md), [ADR-0011](adr/0011-daily-readiness.md), [ADR-0019](adr/0019-garmin-ingestion-and-session-effort.md)). What the API really returns is in [garmin-personal-api.md](garmin-personal-api.md). The Business Developer Program is a future step for multiple users.
- **Infrastructure:** one k3s virtual machine on a Ryzen 7 5700G (16 GB) with Proxmox VE, with PostgreSQL inside the cluster and a nightly copy of the virtual machine on another disk ([ADR-0022](adr/0022-local-backups.md)). Argo CD deploys each release. The platform is described in the private `homelab` repository, and this one holds the image and the manifests ([ADR-0021](adr/0021-production-platform.md)).
- **Built with agents:** instructions in [AGENTS.md](../AGENTS.md), one verification script shared by agents and CI, and architecture tests whose failures explain the fix ([ADR-0017](adr/0017-agent-harness.md)).

## Roadmap

1. **Phase 0 — Foundation:** repository and ADRs, base CI pipeline, k3s and tunnel, backups with a tested restore, first deployment.
2. **Phase 1 — MVP:** metrics ingestion, daily check-in, readiness engine, conversation about your own data, guardrails, read-only MCP server.
3. **Phase 2 — Quality:** agent evals, observability, DAST, staging, push notifications, README and demo.
4. **Phase 3 — Expansion:** goals and long-term memory, nutrition guidance, workout creation (.FIT files first; sending to the watch needs Garmin's Business program), more wearables, mental health (Ataraxia), mobile app.
