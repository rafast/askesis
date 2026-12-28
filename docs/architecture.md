# Architecture

The full, living architecture document is kept here:
https://claude.ai/artifact/8LLSfTyjTibyB4sXWwW7op

## Summary

- **Product:** an iOS app to talk to the Daimon, an AI agent that interprets the user's own health data and helps with training, recovery, goals, nutrition and wellbeing. Code calculates and protects; the LLM interprets and proposes. Guardrails: no medical advice ([ADR-0023](adr/0023-ios-app-around-the-daimon.md)).
- **Readiness:** the summary of the day, push, easy or rest. A deterministic rules engine decides and the LLM explains, with a personal baseline, conservative caps and fixed red-flag rules ([ADR-0011](adr/0011-daily-readiness.md)).
- **Check-in:** six questions answered with scales and closed lists, no free text ([ADR-0018](adr/0018-check-in-answers.md)).
- **Agent:** one agent with our own loop and deterministic tools in process, on Claude Opus 5.6. It proposes and the user confirms before anything is saved. A read-only MCP server exposes the same tools to external AI clients over Tailscale. The domain uses vendor-neutral canonical metrics ([ADR-0012](adr/0012-daimon-agent-architecture.md), [ADR-0024](adr/0024-daimon-agent-design.md)).
- **Photos:** meals and, for goals, the user's own body with the face covered on the iPhone. Askesis never stores them ([ADR-0027](adr/0027-photos.md)).
- **Application:** modular .NET monolith, SwiftUI app for iOS 27 distributed through TestFlight, PostgreSQL, LLM through Microsoft.Extensions.AI, wearable data behind a data-source interface. The app is in English, and the Daimon answers in the language of the question ([ADR-0025](adr/0025-ios-app.md)).
- **Visual identity:** native iOS with one olive accent and the growth rings of a tree as the symbol, lit by a gold light that breathes, described in [DESIGN.md](../DESIGN.md) ([ADR-0031](adr/0031-visual-identity.md), [ADR-0032](adr/0032-light-of-the-symbol.md)).
- **Modules:** HealthData, Prosoche, Readiness and Daimon, joined by Training, Goals, Nutrition and Ataraxia as their stages start. Each has a public interface, in-memory events between them and one deployable process ([ADR-0013](adr/0013-module-boundaries.md)).
- **Data:** one PostgreSQL database with a schema per module and no cross-schema joins, data keyed by local day, append-only readiness with input snapshots, per-module data erasure ([ADR-0014](adr/0014-data-model-and-persistence.md)).
- **API and access:** REST with generated OpenAPI and a generated Swift client, SSE for the Daimon's replies, sign-in with a passkey through Pocket ID with JWT validation in the API, a separate public demo with synthetic data ([ADR-0015](adr/0015-api-contract-and-access.md), [ADR-0026](adr/0026-sign-in-with-pocket-id.md), [ADR-0029](adr/0029-sign-in-without-an-administrator.md)). The API validates the Pocket ID access token on every request.
- **Domain language:** [GLOSSARY.md](../GLOSSARY.md).
- **Wearable data:** Garmin Connect Personal API, pulled by the ingestion worker: last night's data every morning until it arrives, new activities every hour, and one year of history on the first import ([ADR-0008](adr/0008-garmin-personal-api.md), [ADR-0011](adr/0011-daily-readiness.md), [ADR-0019](adr/0019-garmin-ingestion-and-session-effort.md)). What the API really returns is in [garmin-personal-api.md](garmin-personal-api.md). The Business Developer Program is a future step for multiple users.
- **Infrastructure:** one k3s virtual machine on a Ryzen 7 5700G (16 GB) with Proxmox VE, with PostgreSQL inside the cluster and a nightly copy of the virtual machine on another disk ([ADR-0022](adr/0022-local-backups.md)). Argo CD deploys each release. The platform is described in the private `homelab` repository, and this one holds the image and the manifests ([ADR-0021](adr/0021-production-platform.md)).
- **Built with agents:** instructions in [AGENTS.md](../AGENTS.md), one verification script shared by agents and CI, and architecture tests whose failures explain the fix ([ADR-0017](adr/0017-agent-harness.md)).

## Roadmap

1. **Phase 0 — Foundation:** repository and ADRs, base CI pipeline, k3s, backups with a tested restore, first deployment.
2. **Phase 1 — First version**, in five stages. Each one ends with a version on the iPhone and with its agent evals passing ([ADR-0023](adr/0023-ios-app-around-the-daimon.md)):
   1. **Conversation:** sign-in in the API, iOS app with sign-in, publication, real data in production, the agent with its evals, and the conversation in the app, in this order.
   2. **Training and recovery:** check-in, readiness, stretching and strength workouts, Siri, TestFlight, demo and video.
   3. **Goals and memory:** goals with an optional photo, weekly review and memory, then the read-only MCP server.
   4. **Nutrition:** meals by text or photo.
   5. **Wellbeing** (Ataraxia): mood, stress and calming practices.
3. **Phase 2 — Quality:** observability, DAST, staging, push notifications.
4. **Phase 3 — Expansion:** workouts on the watch (.FIT files first; sending them needs Garmin's Business program), comparison of body photos over time, vector search, more wearables, App Store, more users.
