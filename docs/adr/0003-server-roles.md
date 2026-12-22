# ADR-0003: Ryzen as production, iMac as support server

- **Status:** Accepted, refined by [ADR-0021](0021-production-platform.md)
- **Date:** 2026-12-11

## Context

Available hardware: Ryzen 7 5700G with 16 GB RAM, and an iMac mid 2011 (Core i5, 12 GB RAM).

## Decision

The Ryzen runs production. The iMac (with Linux) runs staging, monitoring and local backups.

## Consequences

Production is monitored from a separate machine, so alerts still fire if production goes down. The iMac uses more power for the same work.
