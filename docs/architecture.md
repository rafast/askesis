# Architecture

The full, living architecture document is kept here:
https://claude.ai/artifact/8LLSfTyjTibyB4sXWwW7op

## Summary

- **MVP:** Daimon reads sleep, Body Battery, stress, resting heart rate, HRV and activities, runs a daily check-in (Prosoche) and recommends the day's training with guardrails (no medical advice).
- **Application:** modular .NET monolith + React frontend, PostgreSQL, LLM behind a provider interface, wearable data behind a data-source interface.
- **Wearable data:** Garmin Connect Personal API, pulled once a day by the ingestion worker ([ADR-0008](adr/0008-garmin-personal-api.md)). The Business Developer Program is a future step for multiple users.
- **Infrastructure:** Ryzen 7 5700G (16 GB) as production; iMac mid 2011 (i5, 12 GB) for staging, monitoring and backups.

## Roadmap

1. **Phase 0 — Foundation:** repository and ADRs, server hardening, k3s and tunnel, base CI pipeline.
2. **Phase 1 — MVP:** metrics ingestion, daily check-in, training of the day, guardrails.
3. **Phase 2 — Quality:** agent evals, observability, DAST and backups, README and demo.
4. **Phase 3 — Expansion:** nutrition, mental health (Ataraxia), mobile app.
