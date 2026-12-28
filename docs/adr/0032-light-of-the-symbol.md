# ADR-0032: The light of the symbol

- **Status:** Accepted
- **Date:** 2026-12-28

This ADR refines [ADR-0031](0031-visual-identity.md), which allows only olive in the light behind the symbol. The values are in [DESIGN.md](../../DESIGN.md).

## Context

The sign-in screen is the first thing a person sees, and its movement is the signature of the app. A picture cannot show a pace, so the rings and the light were drawn in SwiftUI and compared in the simulator, in dark and light mode, before the implementation.

The olive light looked dull, and in light mode it looked like a stain. The developer wanted more contrast and shine, without losing the organic lines and without excess.

## Options considered

### Color

| Option | Why not, or why |
| --- | --- |
| Olive, the accent | Too close to the lines and to the background to look like light. |
| Gold in the center and green at the edge | Two colors in one light. The developer preferred the gold alone. |
| **Gold** | The color of resin and of light on wood. It stands out in both modes, and the olive lines keep the identity. |

ADR-0031 discarded bronze as the accent because it is close to the orange of a warning. Gold does not have this problem while it only lights the symbol, where nothing can be touched and nothing is a status.

### Movement

| Option | Why not, or why |
| --- | --- |
| A light that turns | It looks like a radar. |
| A pulse from the center to the edge | It only leaves. It repeats, but it does not feel alive. |
| **A breath** | The light grows from the center and goes back, like the breathing of a calm person. |

### Rhythm

| Option (breathe in, hold, breathe out, hold) | Why not, or why |
| --- | --- |
| 4, 4, 4, 4 seconds | Known as box breathing. Half of the time the light holds, which suits a guided exercise more than a sign-in screen. |
| 3, 3, 3, 3 seconds | Equal phases, but a short breath out. |
| 4 and 6 seconds, almost without holding | Calm, but it turns around too soon. |
| **4, 2, 6, 2 seconds** | The four phases are there, and the long breath out sets a calm pace. |

## Decision

- **The light of the symbol is gold.** Gold exists only in this light and in the lines it touches. Buttons, links, selected options and charts stay olive, which is still the only accent color.
- **Gold never carries information.** It is not a state, a category or a reward.
- **The light breathes**, in a cycle of 14 seconds, and the lines get a little thicker where its edge passes.
- **It is the same breath everywhere the light appears:** on the sign-in screen and while the Daimon thinks.

The three moments of movement and the versions for Reduce Motion, from ADR-0031, stay as they are.

## Consequences

- The app has a second color to protect. A review refuses gold outside the light of the symbol.
- The rhythm was chosen for its look. The app does not call it an exercise and promises no effect on health.
- A light that changes all the time costs more energy than a still one. It draws at most 30 times per second and stops when the app is not in front.
- The pace was judged in the simulator. The smoothness and the colors are confirmed on the iPhone.
