# iOS app

- No third-party libraries, except Apple's OpenAPI generator and its runtime ([ADR-0025](../../docs/adr/0025-ios-app.md)).
- The interface is in English.
- System styles before custom ones.
- Every screen has an accessibility audit.
- Views hold no rules, which live in types tested without the interface.
- No health data, token or user ID in logs.
- Do not edit the project file to add a Swift file.
- `API/Generated` is never edited by hand.
