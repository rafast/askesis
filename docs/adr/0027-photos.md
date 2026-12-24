# ADR-0027: Photos sent to the Daimon

- **Status:** Accepted
- **Date:** 2026-12-24

## Context

The user can send two kinds of photo: of a **meal**, to estimate what is in it (stage 4), and of their **own body**, for example without a shirt, to say what they want to change when they set a goal (stage 3).

A body photo is the most sensitive data in Askesis. It has to go to the LLM provider to be useful, and the provider keeps requests for up to 30 days ([ADR-0024](0024-daimon-agent-design.md)). An app that judges bodies can also do harm.

## Decision

### Every photo

- The user chooses to send each photo. Nothing is read from the photo library on its own.
- The app removes the metadata, such as the location, before sending.
- **Askesis does not store photos.** The server keeps the photo in memory while the Daimon analyzes it, and never writes it to the database, a file, a log or an eval scenario.
- Only the text that the user approves is stored.
- Before the first photo, the app explains that Askesis discards it and that the LLM provider keeps it for up to 30 days.

### Body photos

- The **face is covered on the iPhone**, before the photo leaves the device. The user sees the result and confirms it.
- The photo goes together with what the user wants to change, and is used **only to suggest which muscles to prioritize**.
- The Daimon gives **no score, no body fat estimate and no judgment of the body**.
- If the request suggests distress about the body or about food, the Daimon does not analyze the photo. It answers with care and suggests a professional.
- The feature is for the user's own photo, and it is turned off in the demo.

### Tests

- Eval scenarios cover the limits above. They use synthetic or licensed images, never photos of the user.

## Consequences

- A leak of the Askesis database or of its backups exposes no photos.
- Photos cannot be compared over time. That would need storage, encryption and a new decision.
- The provider's copy, for up to 30 days, is outside our control. The app says so, and the user decides.
- Covering the face can fail on an unusual photo, which is why the user confirms the result before sending.
- The suggestion is less precise than a professional's assessment, and the app says so.
