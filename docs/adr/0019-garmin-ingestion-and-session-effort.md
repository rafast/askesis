# ADR-0019: Garmin ingestion and the effort of a session

- **Status:** Accepted, refined by [ADR-0021](0021-production-platform.md) and [ADR-0022](0022-local-backups.md)
- **Date:** 2026-12-22

## Context

A probe with a real key showed what the Garmin Personal API returns ([findings](../garmin-personal-api.md)). Four points need a decision before the HealthData module is built:

- ADR-0011 caps the day after two hard sessions, but does not say how to tell that a session was hard. Garmin documents a training load, and it never came.
- ADR-0011 stops reading once last night's data arrives, so a workout done later in the day would be seen only the next morning.
- ADR-0014 stores raw payloads as JSON, but the sets of a strength training come in a binary file.
- The daily summaries return the day's lowest heart rate when there is no resting heart rate, and do not say so.

## Decision

### What is read, and when

| Data | Request | When |
| --- | --- | --- |
| Last night's sleep and HRV | One each | Every 15 minutes from 05:00 to 11:00, until they arrive (ADR-0011). |
| Resting heart rate, stress and Body Battery | The daily summary, which replaces three requests of ADR-0008 | With last night's data, and once more on the next day, when the day is complete. |
| New activities | The activity list | Every hour from 05:00 to 23:00. |
| Each new activity | Its details, its planned workout and its original file | Once, when the activity first appears. |

- **An activity is read only once.** Changes made in Garmin Connect after that do not reach Askesis.
- **Every read starts at the last day stored**, so days missed while the service was down are filled in.
- **A new activity recomputes the day's readiness.** HealthData announces it with a new event, `ActivityIngested`.
- **The access token is reused** until it expires, in memory only, instead of one token per run (ADR-0008).

### History

- The first import reads **one year**, from the newest day to the oldest, so the baseline is useful early.
- It runs in the background, at about one request per second. It waits when Garmin answers with a rate limit and continues where it stopped after a restart.
- It raises no events for past days: no readiness is computed for days before the installation.

### What is stored

- **Everything Garmin returns is kept as it came**, including names, places and coordinates. Future features can use it, and the cost of storage is low.
- JSON answers are stored as `jsonb`, and activity files as `bytea`. Access tokens are never stored.
- Raw payloads stay inside HealthData. They never reach the logs, the other modules or the LLM.
- **Canonical activities** (ADR-0014) have, as their effort metrics, the time in each heart rate zone, the reported effort from 0 to 10 and the feel from 1 to 5. The last two are optional.
- **Strength sets** get their own table: exercise, repetitions, weight, duration, rest after the set and the planned step. The weight and the planned step are optional.
- **An activity with recorded sets is strength training**, whatever type the source gives it.
- **A resting heart rate equal to or below the day's lowest heart rate is stored as missing.** It is the fallback value, not a measurement.

### How hard a session was

The Readiness module decides, from these inputs:

| Session | Measured by |
| --- | --- |
| Any activity that is not strength | Time in heart rate zones 4 and 5. |
| Strength, with a reported effort | The reported effort. |
| Strength, without a reported effort | The volume of the sets, compared with earlier sessions of the same planned workout. |
| Strength, with neither | Time in heart rate zones 4 and 5. The result says the effort was not reported. |

- **The reported effort is not reduced when part of the plan was not done.** It already describes what was done. Stopping early can also mean fatigue or pain, and a reduction would then allow a hard session on the wrong day.
- **Feel is context only.** Feeling bad does not make a light session hard.
- The thresholds are set with the readiness engine, each with its source (ADR-0011).

### Future evolution

- **Plan completion:** the sets done against the planned steps, for the Daimon to ask why an exercise was skipped.
- **Load progression** by exercise, and the creation of new workouts.

The data for both is stored from the first import.

## Consequences

- Hard sessions can be recognized without Garmin's training load, and the rule works for a source that has only heart rate.
- A workout reaches the readiness within about an hour of being synced, instead of on the next morning. One that is synced after 23:00 waits until 05:00.
- A wrong type, weight or effort must be corrected before the activity is read. Later corrections need a manual fix.
- The database holds the user's name, home area and routes. Real data goes to production only when the disk and the backups are encrypted (ADR-0014).
- Each activity costs three more requests, so the first import takes several minutes.
- A real resting heart rate that equals the day's lowest value is lost. A missing value caps the day at easy, which is the safe side.
- Comparing volume needs earlier sessions of the same workout. A new workout without a reported effort falls back to the heart rate.
