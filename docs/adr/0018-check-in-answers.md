# ADR-0018: Check-in answers

- **Status:** Accepted
- **Date:** 2026-12-22

## Context

ADR-0011 defines the six questions of the daily check-in but not the form of the answers. The form matters: answering must take under 30 seconds, the readiness engine must read the answers without interpretation, and red-flag symptoms must never be missed because of how they were written. The answers also reach the Daimon, which must not receive personal identifiers (ADR-0012).

## Decision

| Question | Answer |
| --- | --- |
| Sleep quality, energy, mood | A scale from 1 to 5. Higher is always better. |
| Muscle soreness | None, mild, moderate or severe, and the body areas. |
| Pain other than soreness | None, mild, moderate or severe, and the body areas. |
| Signs of illness | Any number of symptoms from a closed list. |

- **Mood** answers the question about stress or mood: 1 is very stressed or low, 5 is calm and well.
- **Every question is answered.** The check-in is optional as a whole, not question by question.
- **No free text.** Areas and symptoms are closed lists, so the rules need no interpretation and no identifier can slip in.
- **Areas follow intensity:** at least one area when there is soreness or pain, none otherwise.
- **Chest pain is a symptom, never a pain area.** It is a red flag. The API rejects the chest as a pain area and points to the symptom, so the red flag cannot be hidden in an ordinary answer. Chest muscle soreness is accepted.
- **Prosoche stores symptoms without judging them.** Which symptoms are red flags is a readiness rule and belongs to the Readiness module (ADR-0011, ADR-0013).
- A check-in is submitted and edited **only on its own local day** (ADR-0014).

## Consequences

- The engine works on numbers and closed lists, so every answer can be covered by a test.
- Something the lists do not cover cannot be recorded. Adding a symptom or an area is a code change, and a new symptom needs a decision on whether it is a red flag.
- Values are stored by name, so renaming a symptom, an area or an intensity needs a data migration.
