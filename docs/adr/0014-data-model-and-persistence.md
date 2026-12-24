# ADR-0014: Data model and persistence

- **Status:** Accepted, refined by [ADR-0019](0019-garmin-ingestion-and-session-effort.md), [ADR-0020](0020-latest-raw-payload.md), [ADR-0021](0021-production-platform.md) and [ADR-0022](0022-local-backups.md)
- **Date:** 2026-12-21

## Context

ADR-0013 splits Askesis into four modules. Each module needs storage that it alone owns, or the boundaries leak through the database. The data is health data: it needs a clear model of time, reproducible readiness results, retention limits and a way to delete everything (engineering standards, privacy).

The MVP has one user and one database server. The model must stay simple without closing the door on more wearables or more users.

## Decision

### Database and module ownership

- **One PostgreSQL database**, with **one schema per module**: `health_data`, `prosoche`, `readiness`, `daimon`.
- Each module has **its own EF Core DbContext and migrations**, mapped to its schema only.
- **No foreign keys and no joins across schemas.** A module refers to another module's data by ID and reads it through that module's public interface (ADR-0013). Consistency across modules is the application's job.
- An architecture test fails if a module maps a table outside its schema.

### Data access

- **EF Core with Npgsql.**
- Raw payloads are stored as `jsonb`.
- Hand-written SQL is allowed inside a module, for example for baseline windows, and stays behind that module's interface.

### Time

- The **local day** is the calendar date on which the user woke up, in the user's time zone. Readiness, check-ins and daily metrics are keyed by local day.
- Instants are stored in UTC as `timestamptz`. Local days are stored as `date`.
- The time zone is configuration, with `America/Sao_Paulo` as the default.
- The SharedKernel's `LocalDay` type (ADR-0013) carries the local day through the code, so a UTC date is never used by mistake.

### HealthData

- **Daily metrics**: a narrow table with one row per value: local day, canonical metric, value, unit and source. Unique on (local day, metric, source).
  - New metrics need no migration.
  - When a second wearable reports the same metric, which source wins is decided then, in a future ADR.
- **Activities**: one canonical table:
  - start (UTC) and local day;
  - canonical category: running, treadmill, racket, strength, cardio machine or other;
  - the source's original activity type;
  - duration, average and maximum heart rate, an effort metric;
  - source and the source's external ID, unique together.

  Whether an activity is a hard session is a readiness rule (ADR-0011), not a stored field.
- **Raw payloads**: one record per fetch: endpoint, requested date range, fetch time and the `jsonb` body. Kept indefinitely so metrics can be rebuilt when a mapping improves, and deleted on request.

### Prosoche

- **One check-in per local day.** The user can edit it during the same day; the row is updated in place and `CheckInSubmitted` is raised again. No edit history.

### Readiness

- Readiness results are **append-only**. Each row stores:
  - the local day, category and factors;
  - an **input snapshot**: the metrics, baselines and check-in the engine used;
  - the rules version;
  - whether it is the current result for that day.
- A recompute adds a row and moves the current flag. Older rows stay, so any result the user saw can be reproduced.
- An **override** references the exact readiness row the user saw, not just the day.

### Daimon

- Conversations and messages are stored with role, text, time, model, prompt version, token counts and tool calls (tool name, arguments and a summary of the result).
- A daily job deletes conversations older than **180 days** (ADR-0012).

### Identifiers

- Every table uses a **UUID v7** primary key, generated in the application with `Guid.CreateVersion7()`. Values are time-ordered, which keeps index inserts cheap.
- Natural keys get unique constraints, such as (local day, metric, source) or (source, external ID), so ingestion can be retried safely.

### User settings

- Time zone and retention periods are typed application configuration, not database tables.
- A profile module replaces this when there is more than one user.

### Data erasure

- Each module exposes a **delete-all operation** in its public interface.
- A host command calls all of them, so the user can erase their data. No module deletes another module's data.

### Encryption at rest

- The production disk is encrypted with **LUKS**, and backups are encrypted by **restic**.
- No column-level encryption in the MVP. Disk and backup encryption cover theft of the machine or the backup; column encryption would add key management without protecting against a compromised application.

## Consequences

- Each module can change its tables without breaking the others, and could move to its own database later.
- Cross-module reports cannot use SQL joins. They go through module interfaces, which costs more code.
- Without foreign keys across schemas, an orphan reference is possible, for example an override pointing to a deleted readiness. Data erasure runs per module and must tolerate this.
- Append-only readiness with input snapshots makes every result reproducible and auditable, at the cost of more rows. One user, one day at a time, keeps this small.
- The narrow metrics table makes new metrics cheap but needs pivoting for reports.
- Raw payloads kept indefinitely grow storage over time. Their retention can be revisited once real sizes are known.
- Security of health data at rest depends on host and backup encryption being configured correctly, which belongs in the infrastructure checks (Phase 0).
