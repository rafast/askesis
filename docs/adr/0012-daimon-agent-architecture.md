# ADR-0012: Daimon agent architecture: tools, MCP and data boundaries

- **Status:** Accepted, refined by [ADR-0023](0023-ios-app-around-the-daimon.md), [ADR-0024](0024-daimon-agent-design.md) and [ADR-0027](0027-photos.md)
- **Date:** 2026-12-12

## Context

The Daimon does more than explain the daily readiness (ADR-0011). In the MVP the user can also ask about their own health data ("why did my sleep get worse this week?"). The long-term vision adds goals, nutrition guidance, workout creation and more wearables (Garmin, Oura, Apple Watch).

The agent needs a design that grows with that vision, keeps health data under control and can be tested. ADR-0004 puts the LLM behind a provider interface; this ADR defines how the agent uses it.

## Decision

### MVP scope

- **In:** daily readiness, and conversation about the user's own data: training, sleep, recovery and habits.
- **Roadmap:** goals, nutrition guidance, long-term memory and workout creation.
- **Language:** the product, the Daimon, the documentation and the eval scenarios are in English.

### Tools, not context stuffing

- The Daimon is a **tool-using agent**. The LLM calls deterministic tools written by us: `get_readiness`, `get_daily_metrics(period)`, `get_activities(period)` and `get_checkins(period)`.
- The LLM never queries the database. It sees only what a tool returns.
- `get_readiness` wraps the readiness engine. The LLM never recomputes or contradicts its result.
- Tools run **in process**, through function calling in **Microsoft.Extensions.AI** (`IChatClient`), which is the provider interface from ADR-0004.
- New capabilities from the roadmap (goals, nutrition, workouts) are added as new tools.

### MCP server as a second adapter

- A **read-only MCP server**, built with the official C# MCP SDK, exposes the same tools to external clients such as Claude Desktop or Claude Code.
- The Daimon does not call its own tools through MCP; MCP is an extra adapter over the same tool implementations.
- It exposes health data, so it is reachable only through Tailscale and requires a token. It is never published through the Cloudflare Tunnel.
- It ships at the end of Phase 1, once the tools are stable, with its own ADR covering access and threat model.

### Canonical metrics

- The domain uses **vendor-neutral metrics**: sleep, overnight HRV, resting heart rate, stress and energy, each recorded with its source.
- Each vendor's raw payload is stored as received, so it can be reprocessed when the mapping improves.
- Vendor-only metrics, such as Garmin's Body Battery, are optional canonical metrics. Nothing required depends on them.
- This applies ADR-0007 to the data model: a new wearable is a new data source that fills the same metrics.

### Conversation limits

- The Daimon answers about the user's data, training, sleep and habits with general, evidence-based guidance.
- It declines diagnosis, medication, supplement dosing and restrictive diets, and suggests a professional.
- Red-flag symptoms follow the fixed rules of ADR-0011.
- These limits are eval scenarios from day one.

### Conversation storage

- Conversations are stored so the user can review them and so they can become eval cases.
- Retention is 180 days, and the user can delete any conversation.
- There is no long-term memory between conversations in the MVP; context always comes from the tools. Long-term memory (injuries, preferences) arrives with goals.

### Data sent to the LLM provider

- Tools return aggregates and trends, not the full raw history.
- No personal identifiers are sent: no name, email or Garmin account ID.
- The provider must not train on API data and must offer short data retention. This is a required criterion when choosing the provider under ADR-0004.

### Workout creation (roadmap)

The Garmin Personal API is read-only. When workout creation arrives, the first version generates workout files (.FIT) for manual import; whether Garmin Connect imports them or they must be copied to the watch is checked then. Sending workouts straight to the watch requires the Training API of Garmin's Business program (ADR-0008, future evolution).

## Consequences

- The agent's behavior is bounded by its tools: what the LLM can see and do is explicit, versioned and testable.
- Adding a capability means adding a tool and its eval scenarios, without changing the agent loop.
- The MCP server demonstrates ports and adapters applied to agents and lets the user query their data from other AI clients, at the cost of one more surface to secure.
- Storing conversations creates health data to protect: it falls under the privacy rules (encryption, retention, deletion, no health data in logs).
- The provider choice is narrowed by its data policy, not only by quality and price.
