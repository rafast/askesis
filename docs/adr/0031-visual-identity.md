# ADR-0031: The visual identity of the app

- **Status:** Accepted, refined by [ADR-0032](0032-light-of-the-symbol.md)
- **Date:** 2026-12-26

This ADR refines [ADR-0025](0025-ios-app.md). The rules a screen follows are in [DESIGN.md](../../DESIGN.md). This ADR records why they are what they are.

## Context

The app has only system styles. The conversation, the summary of the day and the check-in come next, written by an implementer agent, one card at a time. Without a shared direction, each screen would invent its own look.

Health apps often push: scores, streaks to protect, and red for a bad night. Askesis tells a person when to rest, so its look must not turn rest into a failure.

The developer described the product as **a serene sage who values constancy**, and compared three colors on the same screens, drawn in Google Stitch in dark and light mode.

## Options considered

### Accent color

| Option | Why not, or why |
| --- | --- |
| Bronze | Close to the orange of a warning in dark mode. |
| Purple | Wine in light mode, but pink in dark mode, where text needs a light tone to be readable. The app would have two identities. |
| **Olive** | The same identity in both modes. The olive tree lives for centuries and grows slowly. |

The first olive looked like lime and the second like khaki. In dark mode, one tone cannot be deep on a large button and readable in a thin line, so olive has two tones there.

### Symbol

| Option | Why not, or why |
| --- | --- |
| Greek columns, statues or laurels | A costume, and the most common picture of Stoicism. |
| Rings that open and close | Drawn with gaps, they looked like a Wi-Fi sign and a progress circle. |
| **Closed growth rings of a tree** | Each ring comes from a period of constancy. Closed rings have nothing to complete. |

### Movement

| Option | Why not, or why |
| --- | --- |
| A video or an animation when the app opens | It makes the user wait every day, and iOS allows only a still launch screen. |
| A moving background on every screen | It competes with the text and uses battery. |
| **Three moments** | Movement appears where the app greets, answers or thinks. |

## Decision

- **Native first.** The structure, the navigation and the controls are those of iOS. Askesis has its own look in four places only: the accent color, the symbol, the proposal card and the summary of the day.
- **One accent color, olive**, with a deep and a soft tone in dark mode.
- **The symbol is six closed growth rings.** Push, Easy and Rest have the same color, the same outermost ring and the same visual weight. Only the five inner rings move, and the word is always next to them.
- **Red is only for red flags.** No other state has a color of its own, and nothing is green because it is good or red because it is bad.
- **No scores, streaks, badges or mascots.**
- **Movement in three moments:** the sign-in screen, the first summary of the day and the Daimon thinking. Each one has a version for Reduce Motion.
- **The code of Stitch is not used.** Its pictures helped to choose, and the screens are written in SwiftUI.

The values in `DESIGN.md`, such as a color or a duration, can change in a pull request that explains why. Changing one of the decisions above needs a new ADR.

## Consequences

- An implementer agent has one place to look, and a review can point to a rule instead of a taste.
- Few custom parts mean less code, and the rest follows iOS when it changes.
- Olive is close to the green that other apps use for "good". It stays deep, and no screen uses it as a status.
- A user cannot see at a glance, by color, that a day is bad. The word and the main sentence carry it.
- In small sizes Push and Easy look alike, so the symbol never appears without the word when it shows a category.
- The pictures were judged by one person, on a computer. The colors and the movement are confirmed on the iPhone when the first screens exist.
