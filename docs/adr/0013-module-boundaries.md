# ADR-0013: Module boundaries of the modular monolith

- **Status:** Accepted, refined by [ADR-0019](0019-garmin-ingestion-and-session-effort.md) and [ADR-0023](0023-ios-app-around-the-daimon.md)
- **Date:** 2026-12-21

## Context

Askesis is a modular .NET monolith ([architecture summary](../architecture.md)). ADR-0011 and ADR-0012 defined what the readiness engine and the Daimon do, but not where the code lives or how its parts talk to each other. Without explicit boundaries, a monolith tends to become a single tangle where every class can reach every table.

The boundaries must:

- keep the readiness engine testable without the LLM;
- let a new wearable arrive without touching readiness or the agent;
- be enforced by tests, not only by convention;
- allow parts to be split out later without a rewrite, while staying simple for one developer and one user.

## Decision

### Modules

| Module | Owns |
| --- | --- |
| **HealthData** | Data source adapters, the ingestion worker, raw payloads, canonical metrics and activities. |
| **Prosoche** | Daily check-ins. |
| **Readiness** | The readiness engine, daily readiness results, baselines and overrides. |
| **Daimon** | The agent, its tools, conversations and the LLM integration. |

- **Readiness is its own module, not part of the Daimon.** This refines ADR-0011, which placed the engine in the Daimon module. The engine decides without the LLM, so it must not depend on the agent. The Daimon's `get_readiness` tool calls the Readiness module.
- The **MCP server is not a module.** It is an adapter in the host that exposes the Daimon's tools (ADR-0012), like the HTTP API is an adapter for the web app.

### Dependencies

```
HealthData   Prosoche
     \          /
      Readiness
          |
        Daimon  (also reads HealthData and Prosoche)
```

- HealthData and Prosoche depend on no other module.
- Readiness depends on HealthData and Prosoche.
- Daimon depends on HealthData, Prosoche and Readiness.
- No cycles. An architecture test fails the build if a module references one it may not.

### Project layout and visibility

- One .NET project per module.
- Only the module's **public interface** (for example `IReadinessModule`) and its DTOs are `public`. Entities, the DbContext, repositories and services are `internal`.
- No separate `.Contracts` projects. A module's public surface is what the compiler lets other projects see.
- The host project wires the modules, the HTTP endpoints, the hosted services and the MCP adapter.

### Communication

- **Synchronous calls** through the public interfaces, for queries and commands, such as Readiness reading a day's metrics from HealthData.
- **In-memory domain events** for facts other modules react to:
  - `DailyDataIngested` (HealthData), when last night's data for a local day is stored;
  - `CheckInSubmitted` (Prosoche), when a check-in is created or edited.
- Readiness handles both events by recomputing the day's readiness.
- Events go through a small in-process dispatcher defined in the SharedKernel. No mediator library.
- **Readiness computation is idempotent.** Each morning poll also checks whether the day's readiness is up to date, so a lost in-memory event is corrected by the next poll.

### SharedKernel

A minimal shared project with only:

- the event dispatcher interface;
- the `LocalDay` type (ADR-0014);
- the convention of getting the current time from `TimeProvider`, so tests can control the clock.

It holds no business rules and references no module. An architecture test enforces both.

### Deployment

- **One deployable**: the HTTP API, the ingestion worker (a hosted service) and the MCP adapter run in one process.
- The data boundaries that make a later split possible are in ADR-0014.

### Future evolution

When the ingestion worker becomes a separate process, in-memory events are no longer enough. The step then is a **transactional outbox** in the publishing module plus a message broker, keeping the same event contracts. Until then, a broker would add infrastructure with no benefit for a single process.

## Consequences

- The readiness engine can be tested and changed without the agent or the LLM.
- A new wearable changes only HealthData, as long as it fills the canonical metrics.
- Boundaries are checked in CI by architecture tests, not left to code review.
- `internal` by default means more mapping to DTOs at the module edge.
- In-memory events are lost if the process stops mid-handling. The idempotent recompute on the next poll covers this; it would not cover events that have no later retry.
- One process means one failure domain: a crash in the ingestion worker also stops the API. This is acceptable for one user and revisited with the split above.
