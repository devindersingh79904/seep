# Seep Architecture

Android, Unity 6000.7.1f1, upright and sideways. Solo and pass and play are offline; online play uses the server in [online.md](online.md). Rules: [game-rules.md](game-rules.md). Logging: [logging.md](logging.md). Dependencies point inwards only: UI, Persistence, Audio and Haptics use Core; Core uses nothing.

## 1. Assemblies

| Assembly | Unity types | Role |
|:--|:--|:--|
| `Seep.Core` | none | Cards, table and houses, legal moves, match engine, scoring, bots, session, tutorial script, profile, settings |
| `Seep.Persistence` | none | `FileSaveStore`, `SaveCodec`, `MatchCodec` |
| `Seep.UI` | yes | UI Toolkit in C# with `App.uss`. `App` is the composition root and swaps screens. Holds no rules |
| `Seep.Audio`, `Seep.Haptics` | yes | Recorded card sounds and synthesised chimes; Android vibration |
| `Seep.Editor` | editor | `ProjectSetup`: generated assets, player settings, builds. `AppManifest`: app links and backup rules |
| `Seep.PlayTests` | tests | Drive the real screens and save pictures |
| `server/Seep.Server` | none | Accounts, coins, rooms and online matches, on the same Core |

`src/` holds .NET projects that compile the same Core and Persistence files, so `tests/Seep.Core.Tests` runs from the command line without Unity.

## 2. Core

| Type | Contract |
|:--|:--|
| `TableState`, `House` | Immutable. `Apply(move)` returns a new table |
| `MoveRules` | `Legal(...)` lists every legal move, `Validate(...)` returns the reason a move is refused. A test proves the two always agree |
| `MatchEngine` | The only state machine: `Bid`, `Play`, `NextDeal`, `Concede`. Resolves a command completely, then raises its events in order. A command sent from inside a listener returns `Busy` |
| `GameEvent` | Carries the table, hand sizes and side points as they were at that moment, so the UI can replay events without asking the engine about the past |
| `DeckSource` | Supplies shuffled decks and remembers them for saving |
| `BotView` | The only thing a bot receives: copies of public facts and its own hand. No engine, no hidden cards |
| `GameSession` | One match as the screen sees it: event queue, bot turns, privacy shield, saving |

Events of one play, in order: `CardPlayed`, then one of `Captured`, `Thrown`, `HouseBuilt`, `HouseRaised`, `HouseCemented`, `HouseAdded`, then `Seep`, `CardsDealt`, `Leftovers`, `DealScored`, `MatchOver` or `TurnChanged` where they apply.

The same decks and commands always give the same result.

## 3. Saving

- One versioned `key=value` file with a checksum, replaced atomically, with a `.bak`. Plain text, so IL2CPP stripping cannot break it.
- An unfinished match is its options, the decks used so far and every command. Resume replays them through the engine, which refuses anything illegal. Bots rebuild their knowledge the same way.
- Saved after every command, because Android can end an app without warning. Match and score share the file, so a result is counted exactly once.
- The tutorial is never saved and never counted.

## 4. Correlation ID

`App` makes a new 8-character id for each match, restart, resume and tutorial. The engine and session log through a logger bound to it. No match: `[-]`.

## 5. Layout and input

- Real dp, at least 360x640dp, enlarged on tablets, inside the safe area, upright and sideways (`App.FitWidth`, classes `.sideways` and `.wide`).
- The viewer sits at the bottom, the next player on the left, the partner opposite, clockwise. Two players sit opposite each other.
- Input is accepted only when all events have been shown and it is a human's turn.
- Hands on a shared phone hide as soon as the app loses focus, and `FLAG_SECURE` keeps them out of screenshots and recent apps.

## 6. Reuse from Bhabhi

Decision: **copy, not share.** The two apps are released separately, and a shared package would tie their versions together for about 900 lines of code.

| Part | Change |
|:--|:--|
| Logging, random sources, file save, names, on-screen keyboard, haptics | Renamed only |
| Sound player | New chimes for house, pakka, seep, win and loss |
| App shell, UI helpers, card view, editor setup | Adapted: screens, themes, team marks |
| Rules, bots, session, table screen, texts | Written new |

A test fails if a Bhabhi name is left in the project.
