# ADR-0025: A SwiftUI app for iOS

- **Status:** Accepted, refined by [ADR-0031](0031-visual-identity.md)
- **Date:** 2026-12-24

This ADR replaces the React web app in [ADR-0011](0011-daily-readiness.md) and [ADR-0015](0015-api-contract-and-access.md). It also refines the demo of ADR-0015.

## Context

The plan was a React web app that could be installed on the phone. No code of it was written. The product is now a conversation with an agent ([ADR-0023](0023-ios-app-around-the-daimon.md)), used on the phone every day. iOS lets Siri and the system use an app's actions, which a web app cannot offer.

The developer has an iPhone 16 Pro, access to an Apple Developer account and no experience with Swift.

## Decision

### The app

- **SwiftUI**, with **iOS 27** as the minimum version, in `src/ios` of this repository. There is no web app.
- **No third-party libraries** to start with. The one exception is Apple's Swift OpenAPI Generator, with its runtime packages.
- The app is a **client**: the agent, the rules and the data stay on the .NET server.
- The main actions are exposed to Siri through **App Intents**, starting with opening a workout in stage 2.
- The interface is in English.

### Contract with the API

- The REST API, the OpenAPI document and the streaming with Server-Sent Events of ADR-0015 stay.
- The **Swift client is generated** from the OpenAPI document, in place of the TypeScript one. CI fails when the client and the document no longer match.

### Distribution

- **TestFlight only**, through the Apple Developer account the developer has access to. The App Store is out of scope.
- The README has a short video for people without an iPhone.

### Demo

- The app has a **"Try the demo"** button that needs no sign-in.
- It talks to the separate instance of ADR-0015, with its own database and synthetic data only.
- Each device has a limit of questions, and the demo has its **own spending limit of US$ 10 per month**. When it is reached, the demo says so and stops answering.
- Body photos are turned off in the demo.

## Consequences

- The project shows an agent integrated with the system, which is the reason for the change.
- People without an iPhone see only the video.
- iOS 27 as the minimum keeps the code simple and leaves older devices out.
- A TestFlight build expires after 90 days, so the demo needs a new build at least that often.
- CI needs a macOS runner to build and test the app.
- The API contract matters more than with a web app: an installed app is not updated at the same time as the server, so an API change must keep the previous build working.
