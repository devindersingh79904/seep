# UI Spec

Look: [DESIGN.md](../DESIGN.md). Rules: [game-rules.md](game-rules.md). Texts in all languages: `Assets/Seep/UI/Strings.cs`. Pictures of the real screens: run the play tests, then see `Builds/screens`.
The Stitch pictures in `artifacts/design/new/` show an older design and are no longer followed.

| Screen | Content |
|:--|:--|
| Home | Profile, coins (when online), Play online, Play solo, Pass and play, Rules, Score, Settings. The tutorial is offered once |
| Setup | Players 2 / 4, One deal / Baazi, Houses Multiple / Fix 2; bot level (solo) or names and seats (pass and play, at least two people) |
| Rules, Tutorial | Nine short sections; nine steps on the real table |
| Score, Settings, Privacy policy, Terms | Offline statistics; settings apply at once and are saved |
| Online | Coins, daily reward or free refill, the same game options, entry, room code, Quick play, Room with friends |
| Room | Code with Copy and Share, seats, add a bot, Ready, Start. Quick play shows "Finding players" instead |
| Player sheet | Win %, left early %, games, best streak, seeps; hide messages, block, report |
| Account | Record, Facebook login, blocked players, name, delete account |
| Coin history | Every movement with the balance after it, 20 per page |

## Table
Top to bottom: menu, deal and bid, rules (online: ready-made messages); score strip; the other players; houses and loose cards; you, the status line and Sort; the action button; your hand.

| State | What is shown |
|:--|:--|
| Bidding | Four cards, four face-down cards, buttons 9 to K. Values not in the hand are disabled |
| Redeal | The bidder's four cards, why no bid is possible, who deals again |
| Your turn | "Your turn". Cards without a move are grey when "Show possible moves" is on |
| One move | A gold button that names the move; the table cards it uses are outlined |
| Several moves | A list with one plain sentence per move. Never chosen silently. Tapping a table card also selects the move that uses it |
| Not allowed | A line that says why, for example "Keep this K: you own the K house" |
| Tap a house | Its sets, owners and points |
| Seep | Banner with the bonus, confetti for your own team |
| Deal over (baazi) | Card points, seeps, total, lead bar to 100 |
| Result | Winner, reason, coins won or lost, new balance, every deal, whether the shuffle check passed |

**Pass and play:** "Pass the phone to ..." covers everything before another person's cards appear. Leaving the app hides them at once.

**Online:** a ring runs out with the 30 seconds of a turn; the last 10 are counted down in words. After two missed turns a bot plays until the player returns. Connection lost: a red line, and the game goes on when it is back. Leaving asks first and names the coins that are lost.

**Never shown online:** other players' cards and coins, and network addresses.

## Checked by tests
Texts fit in four languages at 360 and 390dp; no button is smaller than 48dp; nothing overlaps at any turn; the keyboard never covers the field; Back closes one thing at a time.
