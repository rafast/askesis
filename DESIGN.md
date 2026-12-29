# Design

How Askesis looks, moves and speaks. Every screen of the app follows this document. The reasons are in [ADR-0031](docs/adr/0031-visual-identity.md) and [ADR-0032](docs/adr/0032-light-of-the-symbol.md), and the terms in the [glossary](GLOSSARY.md).

> **Askesis is a serene sage who values constancy.** It says little, explains why, and remembers that results come from routine, not from one perfect day.

The sage is in the voice and the pace, never in a drawing of a person.

## Principles

- **Native first.** Use the navigation, lists, buttons and sheets of iOS. Askesis has its own look in four places only: the accent color, the symbol, the proposal card and the summary of the day.
- **One main idea per screen.** The conclusion first, then the factors, then the charts.
- **Space before lines, lines before boxes.** When a screen feels full, remove something.
- **Rest is not a failure.** Push, Easy and Rest always have the same visual weight.

## Color

| Name | Use | Dark | Light |
| --- | --- | --- | --- |
| `background` | Behind everything | `#10120D` | `#F7F8F4` |
| `card` | Cards, lists and bubbles | `#1B1E17` | `#FFFFFF` |
| `text` | Main text | `#F1F2EC` | `#1A1C16` |
| `secondaryText` | Captions and details | `#A9AD9F` | `#5A5E52` |
| `accent` | Symbol, links, small labels and today's point in a chart | `#90A064` | `#4A5729` |
| `accentFill` | Filled buttons and selected options | `#596732` | `#4A5729` |
| `onAccentFill` | Text and icons on `accentFill` | `#F1F2EC` | `#FFFFFF` |
| `chartBand` | The user's usual range in a chart | `#2E331E` | `#DDE1CC` |

- Views use the names, from the asset catalog, and never a hexadecimal value.
- Olive marks what the user can touch, what is selected, the symbol and today. It never means "good".
- **Red is only for red flags**, with the red of the system.
- **Gold is only for the [light of the symbol](#light).** It never marks a state, a button or a text.
- No gradients, except this light.
- Text has a contrast of at least 4.5:1 on the backgrounds of the table. A new combination is calculated before it is used.
- In dark mode, `accentFill` has only 2.74:1 against `card`. A selected option therefore also has bold text in `onAccentFill`. If it is hard to see on the iPhone, `#616F39` has 3.09:1 and keeps the text readable.

## Type

- **SF Pro** for almost everything, and **New York** (`.fontDesign(.serif)`) only for the main sentence of a screen and the title of a proposal.
- Only the text styles of the system, such as `.body` and `.title`, so the text follows the size the user chose. No fixed sizes.

## Symbol

The growth rings of a tree: age brings wisdom, and each ring comes from a period of constancy.

- **Six rings, always closed**, drawn with thin and slightly uneven lines in `accent`, with the center slightly off.
- No gaps, no round line ends and no filling up. It must not look like Apple's activity rings or a progress circle.
- The outermost ring never changes. For a readiness category, only the five inner rings move:

| Category | Inner rings |
| --- | --- |
| Push | Close to the outermost ring, with an open center. |
| Easy | Evenly spaced. This is also the symbol of the app when there is no category. |
| Rest | Gathered around the center. |

- The category always has its word next to the symbol, because small versions look alike. VoiceOver reads the word and skips the drawing.
- The app icon is the same shape with fewer rings and no lines, so it reads when small: four filled discs, from bronze to a light gold at the center. They are the [light](#light) of the symbol, drawn in steps, on olive or on a dark background.

### Light

A gold light that breathes behind the rings. It is always strongest at the center and softer as it spreads, with a faint glow around the symbol.

| Name | Use | Dark | Light |
| --- | --- | --- | --- |
| `lightCore` | The center of the light | `#FBC94E` | `#FFD659` |
| `lightMiddle` | Halfway, and the glow | `#E3A124` | `#EDB02E` |
| `lightEdge` | Where the light ends | `#C2861E` | `#D9A23A` |
| `lightLine` | The lines of the rings, where the light touches them | `#FFF6DC` | `#80560F` |

| Phase | Time | What the light does |
| --- | --- | --- |
| Breathe in | 4 s | Grows from the center to the outermost ring. |
| Hold | 2 s | Swells very softly, so it never freezes. |
| Breathe out | 6 s | Goes back to the center. |
| Hold | 2 s | Rests on the smallest ring, like an ember. |

- The lines get thicker where the edge of the light passes, like the line of a brush. The rings do not move.
- The lines are easy to see over the light at every moment, in dark and light mode.
- The still light of Reduce Motion covers a little more than half of the rings.
- The light is never under text or buttons.

## Components

- **Proposal card:** the most important element of the conversation. It has the label "Proposal", a title in New York, the details, a filled button to save, and options to edit and to decline. It says "Nothing is saved until you confirm." It must not look like a message.
- **Messages:** the user's message has a quiet bubble on the right. The Daimon's answer is plain text on the background, with its source in a small line below.
- **The Daimon** is represented by the symbol. No robot, face or sparkles.
- **Selected option:** `accentFill` and bold text, so it is clear without seeing the color.
- **One filled button per screen or card.** The other actions are plain.
- **Charts** use Swift Charts: the usual range as a band in `chartBand`, a thin line, today as one point in `accent`, and a sentence that says what the chart shows.

## Voice

The interface is in English.

- The answer first, then the reason, with the user's own data: "Go easy today. Your body is still recovering from Thursday."
- Calm and direct. Short sentences.
- Say when data is missing.
- No exclamation marks, guilt, empty praise or emojis.
- Lightness comes from the words, such as "See you tomorrow."
- A safety text is shown exactly as it is written in code.

## Movement

The app is still, except in three moments:

| Moment | What moves | With Reduce Motion |
| --- | --- | --- |
| Sign-in screen | The rings are drawn one by one, from the center out, in about 2 seconds. Then the [light](#light) starts to breathe behind them. | The rings are already drawn, and the light is still. |
| Summary of the day, the first time it appears that day | The rings settle into the position of the category in about half a second. The text is already visible. | The rings are already in position. |
| The Daimon thinking | The light breathes behind the rings, with the same rhythm, and fades when the answer arrives. | The light is still. |

- **Movement never makes the user wait.** Buttons work from the first instant.
- The light draws at most 30 times per second, and stops when the app is not in front.
- The launch screen has only the background color. No video or animation when the app opens.
- The transitions of iOS stay as they are.
- The movement is made in code, and the interface tests run with it turned off.

## Accessibility

- With very large text, nothing is cut: lines wrap, buttons grow, and options side by side become a vertical list.
- No information depends only on color, on the symbol or on movement.
- Every screen works in dark and light mode, with VoiceOver and with Reduce Motion.

## What Askesis never has

Scores out of 100, streaks to protect, badges, medals, confetti, mascots, traffic-light colors, stock photos, columns, statues, laurels or Greek-looking letters.
