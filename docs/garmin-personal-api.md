# Garmin Personal API: what a real key showed

[ADR-0008](adr/0008-garmin-personal-api.md) left questions that only a real key could answer. [`scripts/garmin-probe.cs`](../scripts/garmin-probe.cs) asked them on 2026-12-22, with one account. It reports field names, types and counts, so this page has no health data.

The [official documentation](https://developer.garmin.com/gc-developer-program/personal/swagger-docs/) describes every endpoint. This page has only what it leaves out or gets wrong.

## Answers to the open questions

| Question | Answer |
| --- | --- |
| Rate limits | Not published. 29 requests at about one per second were all accepted, and no answer had a rate limit header. |
| Range per request | Documented: sleep and Body Battery 31 days, stress 28 days, daily summaries 1 year. HRV has no documented limit and accepted 365 days. |
| History | Sleep, HRV and daily summaries exist for one year ago. Nothing came for two years ago; the probe cannot tell whether the limit is Garmin's or the account's. |
| Last night's data | Sleep and HRV for the current day were there at 12:18. How early they arrive after waking up is still open. |

## Connection

- **TLS 1.3 only.** .NET on macOS needs the `System.Net.Security.UseNetworkFramework` switch, or the connection fails before any request.
- **The token is the whole body**, as `text/plain`. It is not JSON.

## Data that differs from the documentation

- **Training effect and training load have no numbers.** `aerobicTrainingEffect`, `anaerobicTrainingEffect` and `activityTrainingLoad` are documented but never came, neither in the list (20 activities) nor in the details (10 activities). Only text labels came.
- **The workout compliance score never came** either (`directWorkoutComplianceScore`).
- **Sleep start and end are numbers**, in milliseconds since 1970, although documented as dates in text.
- **The sleep score is `sleepScores.overall.value`.** `sleepQualityTypePK` and `sleepResultTypePK` were null on every day.
- **Fields without a value are usually left out**, not sent as null.
- **An empty range has two forms:** HRV answers 204 without a body, and sleep answers 200 with an empty list. Inside a range, HRV leaves out the days without data.

## Where the effort of a session is

| Data | Endpoint | Notes |
| --- | --- | --- |
| Time in each heart rate zone (`hrTimeInZone_1` to `hrTimeInZone_5`, in seconds) | Activity list | In every activity. Not in the details. |
| Effort and feel the user reports (`summaryDTO.directWorkoutRpe`, `summaryDTO.directWorkoutFeel`) | Activity details | One request per activity. Optional on the watch, so they can be missing. The probe saw them only for strength training; the first import also found them in runs. |
| Sets, repetitions, weight and volume per exercise (`summarizedExerciseSets`) | Activity list | Strength training only. |
| The planned workout, with its steps | `/activity-service/activity/{activityId}/workouts` | See below. |
| Each set done | `/download-service/files/activity/{activityId}` | See below. |

The effort values fit a scale from 0 to 100 in steps of 10, and the feel values fit 0 to 100 in steps of 25. Garmin does not document the scales.

## Planned workout and sets done

Checked with two strength trainings that followed workouts planned in Garmin Connect.

- **The plan** has the exercise, the repetitions or time, the rest and the notes of each step. Repeated sets are one step of type `REPEAT_UNTIL_STEPS_CMPLT`. The planned weight came empty.
- **The sets done** are only in the original activity file, a zip with one FIT file. Each `set` message (number 225) has the duration, whether it was active or rest, the exercise and the repetitions. The weight is missing in some active sets.
- **Sets point to their planned step** (`wkt_step_index` in the file, `stepIndex` in the plan). Every planned exercise had a set, so the two can be compared. A set can also come without a planned step.

## Traps for the adapter

- **The user can change an activity after it was read.** A strength training changed to gym and fitness equipment in Garmin Connect was no longer found as strength training. Changing it back fixed it. The type alone is not enough to recognize a strength training. [ADR-0019](adr/0019-garmin-ingestion-and-session-effort.md) reads each activity only once, so later changes are not seen.
- **Resting heart rate has a silent fallback.** In the daily summaries, `heartRate.restingValue` is documented as the day's lowest heart rate when there is no resting value, and nothing in the answer tells them apart. `restingHeartRate` in `/usersummary-service/usersummary/daily` has no such note, but answers one day per request; the probe did not call it.
- **Activities carry personal data:** the owner's name and photo, the start and end coordinates, the place and a free text title.
- **`startTimeGMT` and `startTimeLocal` have no offset.** Read the first one as UTC.
- **Corrections in Garmin Connect may not reach the sets.** The adapter reads them from the original file of the watch. Whether that file changes after an edit was not checked.
- **Activity types** have a [public list](https://connect.garmin.com/web-translations/activity_types/activity_types.properties). Padel is `paddelball`, the stair stepper is `stair_climbing`, and beach tennis has no type of its own.
- **A sleep record can have `calendarDate` null.** It is a day without sleep data: it has only the sleep need and, at times, a nap.
- **Whole weeks can have no daily data** and still have activities, as when the watch is worn only to train.
- **Daily summaries already include** stress, Body Battery and heart rate, so one request can replace three.
