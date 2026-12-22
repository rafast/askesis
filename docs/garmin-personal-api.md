# Garmin Personal API: what a real key showed

[ADR-0008](adr/0008-garmin-personal-api.md) left questions that only a real key could answer. [`scripts/garmin-probe.cs`](../scripts/garmin-probe.cs) asked them on 2026-12-22, with one account and 29 requests. It reports field names, types and counts, so this page has no health data.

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

- **Training effect and training load have no numbers.** `aerobicTrainingEffect`, `anaerobicTrainingEffect` and `activityTrainingLoad` are documented but came in none of the 20 activities. Only their text labels came.
- **Every activity had the time in each heart rate zone** (`hrTimeInZone_1` to `hrTimeInZone_5`, in seconds), and average and maximum heart rate.
- **Sleep start and end are numbers**, in milliseconds since 1970, although documented as dates in text.
- **The sleep score is `sleepScores.overall.value`.** `sleepQualityTypePK` and `sleepResultTypePK` were null on every day.
- **Fields without a value are usually left out**, not sent as null.
- **An empty range has two forms:** HRV answers 204 without a body, and sleep answers 200 with an empty list. Inside a range, HRV leaves out the days without data.

## Traps for the adapter

- **Resting heart rate has a silent fallback.** In the daily summaries, `heartRate.restingValue` is documented as the day's lowest heart rate when there is no resting value, and nothing in the answer tells them apart. `restingHeartRate` in `/usersummary-service/usersummary/daily` has no such note, but answers one day per request; the probe did not call it.
- **Activities carry personal data:** the owner's name and photo, the start and end coordinates, the place and a free text title.
- **`startTimeGMT` and `startTimeLocal` have no offset.** Read the first one as UTC.
- **Daily summaries already include** stress, Body Battery and heart rate, so one request can replace three.
