# ADR-0007: Abstract the wearable data source

- **Status:** Accepted
- **Date:** 2026-12-11

## Context

The official Garmin API requires approval in the developer program, which may take time or be denied.

## Decision

Ingestion depends on a data-source interface, with implementations for Garmin and alternatives (Health Connect, Apple Health, file import).

## Consequences

The MVP does not block on Garmin approval and the app can support other wearables.
