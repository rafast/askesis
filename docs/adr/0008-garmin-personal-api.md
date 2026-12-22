# ADR-0008: Use the Garmin Connect Personal API for the MVP

- **Status:** Accepted, refined by [ADR-0019](0019-garmin-ingestion-and-session-effort.md)
- **Date:** 2026-12-12

## Context

Garmin offers two ways to read Garmin Connect data:

- **Personal API:** a user reads their own data with a self-generated API key. No approval is needed. Data is pulled. Garmin states it is "not intended for commercial applications serving multiple end users".
- **Developer Program (Business):** for organizations with many users. Access needs Garmin's approval, data is pushed through webhooks, the Starter tier has no historical data, and new requests were paused for part of 2026.

The MVP has a single user (ADR-0001). ADR-0007 already puts the data source behind an interface.

## Decision

The MVP reads Garmin data through the Personal API, implemented as the Garmin adapter of the data-source interface.

- **Authentication:** the API key is exchanged for an access token at `POST https://personal.connectapi.garmin.com/personalapitoken-service/personal-api/personal-api-key/token` (header `Authorization: ApiKey <key>`). Tokens last 24 hours and there are no refresh tokens, so the worker requests a new token on each run and keeps it in memory only.
- **Key lifetime:** 180 days. Garmin emails a reminder one week before expiry.
- **Ingestion:** a scheduled worker pulls the previous day's data once a day, after waking hours start.
- **Metrics and endpoints** (base URL `https://personal.connectapi.garmin.com`):

| Metric | Endpoint |
| --- | --- |
| Sleep | `/sleep-service/sleep/dailySleep`, `/sleep-service/sleep/dailySleepSummariesByDate` |
| Body Battery | `/wellness-service/wellness/bodyBattery/reports/daily` |
| Stress | `/usersummary-service/stats/stress/daily/{startDate}/{endDate}` |
| Resting heart rate | `/usersummary-service/usersummary/daily`, `/wellness-service/wellness/dailyHeartRate` |
| HRV | `/hrv-service/hrv/daily/{fromDate}/{toDate}` |
| Activities | `/activitylist-service/activities/search/activities`, `/activity-service/activity/{activityId}` |

HRV joins the MVP metrics: it is a strong recovery signal for the push, easy or rest decision. The API has no Training Readiness endpoint, so Daimon computes its own recommendation.

## Consequences

- No dependency on Garmin's approval, and no public webhook endpoint on the homelab: the worker only makes outbound calls.
- The API key is a secret: stored in a password manager, and in the cluster as an encrypted Kubernetes Secret (Sealed Secrets or SOPS). It never enters the repository.
- Monitoring must alert when the key is close to expiry or token requests fail.
- The public demo cannot use real health data; it uses synthetic or file-imported data through another data-source implementation.
- Open questions, to check with the first real key: rate limits, maximum date range per request and how much history is available.

### Future evolution: Developer Program (Business)

- **Trigger:** Askesis opens to users other than the author (beta testers or a product).
- **Changes:** a new data-source implementation with push webhooks, per-user OAuth, multi-tenant data and LGPD compliance (privacy policy, consent, data deletion). The domain does not change.
- **Cost:** Starter is reported as free; Enterprise is reported to start billing in April 2027. Check current terms before applying.

## References

- [Garmin Connect Personal API](https://developer.garmin.com/gc-developer-program/personal/personal-api/)
- [Personal API FAQ](https://developer.garmin.com/gc-developer-program/personal/personal-faq/)
- [Personal API Swagger docs](https://developer.garmin.com/gc-developer-program/personal/swagger-docs/)
- [Garmin Connect Developer Program overview](https://developer.garmin.com/gc-developer-program/overview)
