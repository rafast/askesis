# ADR-0020: Keep the latest raw payload of each period

- **Status:** Accepted
- **Date:** 2026-12-22

## Context

ADR-0014 keeps one raw payload **per fetch**. ADR-0019 then decided to look for last night's data every 15 minutes, from 05:00 to 11:00. Together they would store up to 25 almost equal copies of the same days every morning, and most of them are from before the watch synced.

Raw payloads exist so that metrics can be rebuilt when a translation improves. Only the latest answer for a period is useful for that: it has everything the earlier ones had.

## Decision

- HealthData keeps **one raw payload per source, endpoint and period**. A new answer for the same period replaces the stored one, with its fetch time.
- Different periods stay apart, even when they share days, such as yesterday and today, and then today and tomorrow.
- Everything else in ADR-0014 and ADR-0019 stands: the payload is stored as it came, is kept indefinitely and never leaves HealthData.

## Consequences

- A normal morning adds one row per endpoint, whatever the number of reads.
- It is not possible to see what the source answered earlier for the same period, such as a value that Garmin corrected later. The input snapshot of each readiness (ADR-0014) still has the values the engine used.
- When periods share days, rebuilding a metric must use the payload with the latest fetch time.
