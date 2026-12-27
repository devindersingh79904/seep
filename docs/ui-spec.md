# UI Spec

Look: [DESIGN.md](../DESIGN.md). Rules: [game-rules.md](game-rules.md). Texts in all languages: `Assets/Seep/UI/Strings.cs`. Pictures of the real screens: run the play tests, then see `Builds/screens`.
The Stitch pictures in `artifacts/design/new/` show an older design and are no longer followed.

| Screen | Content |
|:--|:--|
| Home | Profile and coins; Continue when a game is unfinished; three large buttons Play online, Play solo, Pass and play; Rules, Score, Settings small at the bottom. The tutorial is offered once |
| Setup | Players 2 / 4, One deal / Baazi, Houses Multiple / Fix 2; bot level (solo) or names and seats (pass and play, at least two people) |
| Rules, Tutorial | Nine short sections; nine steps on the real table |
| Score, Settings, Privacy policy, Terms | Offline statistics; settings apply at once and are saved |
| Online | Coins, daily reward or free refill, the same game options, entry, room code, Quick play, Room with friends |
| Room | Code with Copy and Share, seats, add a bot, Ready, Start. Quick play shows "Finding players" instead |
| Player sheet | Win %, left early %, games, best streak, seeps; hide messages, block, report |
| Account | Record, Facebook login, blocked players, name, delete account |
| Coin history | Every movement with the balance after it, 20 per page |

## Table
Top to bottom: menu, deal and bid, rules (online: ready-made messages); score strip; the table; you, the status line and Sort; the tick and cross; your hand.

**Seats:** with four players the partner sits at the top and the opponents left and right; with two the opponent sits at the top. Houses and loose cards lie between them.

**Playing a card: place, then take.** Drag a card from the hand. Everything it can be used with gets a green edge, and the cards of the move under the card get a gold one.

- **On the table** (a card, a house or the felt): the card stays there, a little below what it was put on. Under the table are a cross, the move in words and a tick. The tick plays it, the cross takes it back. With several possible moves the words show "1/3"; a tap on them, or on a table card, shows the next one.
- **On your pile** (the two card backs beside your picture): the card picks up at once. A placed card can also be dragged on to the pile. If the card picks up nothing, the game says so.
- **Anywhere else:** the card goes back to the hand.

Tapping does the same without dragging: tap the card, tap table cards to change the move, tap the tick. Cards that are picked up fly to the pile of whoever took them.

**Why not:** a refused move always names the real reason. 7 on 6 without a K in the hand: "7♥ + 6♠ would make house K (13), but you have no other K in your hand to pick it up later".

**End of the match:** the table stays for a moment with "You won!" (and confetti) or "You lost", then the result page opens.

| State | What is shown |
|:--|:--|
| Bidding | Four cards, four face-down cards, buttons 9 to K. Values not in the hand are disabled |
| Redeal | The bidder's four cards, why no bid is possible, who deals again |
| Your turn | "Your turn". Cards without a move are grey |
| One move | Cross, the move in words, tick; the table cards it uses are outlined |
| Several moves | Cross, the current move in words with "1/3", tick. Never chosen silently. Tapping a table card, or the words, shows the next move |
| Not allowed | A line that says why, for example "Keep this K: you own the K house" |
| Menu | Continue game, Rules, Home, Restart, Concede, then the settings. A game on this phone stands still; an online game goes on. A lesson has no Restart or Concede |
| Tap a house | Its sets, owners and points |
| Seep | Banner with the bonus, confetti for your own team |
| Deal over (baazi) | Card points, seeps, total, lead bar to 100 |
| Result | Winner, reason, coins won or lost, new balance, every deal, whether the shuffle check passed |

**Leaving:** Back closes a dialog, page or chosen card first, then opens the menu. Home, and Back on the deal summary, ask "Continue game / Home" and save the match. Back on the home page asks "Continue game / Exit". Restart and Concede ask too, because they count as a loss.

**New version:** asked from Google Play at launch and on coming back. Shown on the home page only, never during a match or in a room: "Update available" with what is new (from the server, else a general line), Update now and Later. Later keeps quiet for three days. The download runs during play, then "Restart now". A critical version (priority 4 or 5) covers every page with Update now only; Back leaves the app. No answer from Google Play, no connection, or the newest version: nothing is shown.

**Settings:** name and colour; language; table (five colours) and card back (three colours), chosen by tapping the colour; speed; sound, vibration, notifications, four-colour cards, less motion; the under-9 rule; privacy policy and terms.

**Online lobby:** daily reward, then the table in one line ("4 players · Baazi · Multiple", "Entry 500 · Win 1,000") with Change, which opens players, match, houses and entry coins. Below: join with a code. The two buttons at the bottom are Quick play and Room with friends.

**Pass and play:** "Pass the phone to ..." covers everything before another person's cards appear. Leaving the app hides them at once.

**Online:** a ring runs out with the 30 seconds of a turn; the last 10 are counted down in words. After two missed turns a bot plays until the player returns. Connection lost: a red line, and the game goes on when it is back. Leaving asks first and names the coins that are lost.

**Never shown online:** other players' cards and coins, and network addresses.

## Checked by tests
Texts fit in four languages at 360 and 390dp; no button is smaller than 48dp; nothing overlaps at any turn; the keyboard never covers the field; Back closes one thing at a time.
