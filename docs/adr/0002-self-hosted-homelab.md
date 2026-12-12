# ADR-0002: Self-host on a homelab instead of a public cloud

- **Status:** Accepted
- **Date:** 2026-12-11

## Context

Azure costs are too high for a personal project. Two idle computers are available.

## Decision

Host the application on a self-managed homelab.

## Consequences

Zero cloud cost and a showcase for DevSecOps. Uptime depends on home power and internet; mitigated with a UPS and a status page. Containers and infrastructure as code keep a future cloud migration possible.
