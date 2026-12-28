# UI Spec

Look: [DESIGN.md](../DESIGN.md). Rules: [game-rules.md](game-rules.md). Texts in all languages: `Assets/Seep/UI/Strings.cs`. Pictures of the real screens: run the play tests, then see `Builds/screens`.
Design pictures: the `Revamp3`, `Revamp4` and `Revamp5` screens in the Stitch project, copied to `artifacts/SEEP-54/stitch/`. The pictures in `artifacts/design/new/` are older and no longer followed.

| Screen | Content |
|:--|:--|
| Home | Profile, settings, coins. Two tabs, **Online** and **Offline**, each with its own games, unfinished game and history. Offline: Play starts at once with the last options, Change opens them, Pass and play. Online: Quick play, Create room, join with a code. Learn, Rules, Score at the bottom |
| Setup | The card table with everybody in their place, below it one line for each choice: Players, Match, Houses, Bots. Solo: a tap on your picture changes name and colour. Pass and play: a tap on a player changes the name and person or bot; Swap partners in the middle; at least two people. Online: the prizes lie on the table. All of it fits an upright phone without scrolling |
| Rules, Tutorial | How a card is moved, then nine rules, each with a small picture of cards and short points; nine steps on the real table |
| Score, Settings, Privacy policy, Terms | Score: you on the table with your win rate, six tiles, a quiet reset. Settings apply at once and are saved |
| Room | Code with Copy and Share, four seats in their real places, a bot switch per free seat, Ready, Start. Start fills free seats with bots when the table allows bots |
| Player sheet | Win %, left early %, games, best streak, seeps; hide messages for this game or always, block (asks first), report with a reason |
| Account | A page like the score: you on the table with your win rate, three tiles, login, coin history, a quiet way to delete the account |
| Coin history | Every movement with the balance below it, 20 per page. Back leads to the page it was opened from |

## Table
Every part has its own fixed place, so nothing jumps or overlaps: menu, score and messages; the table; the turn bar with your picture, whose turn it is, who is next, hint, sort and your pile; your hand. Sideways, the score and the turn bar stand left of the table and the hand lies below both.

**Seats and turns are clockwise.** You sit at the bottom, the next player left, your partner opposite, the last one right. A ring marks the active player, a "Next" tag the one after, small chevrons in a corner show the direction, and the turn bar names both. All three change together.

**Playing a card: one tap or one drag.** There is no tick and no second tap.

- **Tap** a card: with one meaning it is played. With several, the turn bar offers each result in words ("Build house 10", "Pick up 5"; the sum is added only where two would read the same), and one tap on it plays it. Tapping table cards narrows the choice.
- **Drag** a card onto a card, a house, the felt or your pile and let go: that is the move. The place below the card turns gold and says what will happen. A card that cannot be thrown goes to the nearest place that takes it. The empty felt only throws a card, it never picks up.
- **Two or three meanings on one place:** they stand side by side there while the card is over it ("Pick up house 10", "Make house 10 pakka"). Let go on the left or right side, or on the words, and that is played. Exactly in the middle it asks with buttons.
- **Table cards can be dragged too:** put a 4 on a 6, then a 10 from the hand on both. Gathering is not a move; without a hand card that takes them together they slide back.
- **Undo:** a pickup that was not chosen from a list waits 2.2 seconds with an Undo button. Nobody else sees it before, and online the server hears of it only then. Not in a lesson, nor in the last 5 seconds of an online turn.
- **Over the hand, or where it fits nothing:** the card goes back and nothing changes.

**Why not:** a refused move always names the real reason. 7 on 6 without a K in the hand: "7♥ + 6♠ would make house K (13), but you have no other K in your hand to pick it up later".

**End of the match:** the table stays for a moment with "You won!" (and confetti) or "You lost", then the result page opens.

| State | What is shown |
|:--|:--|
| Bidding | Four cards, four face-down cards, buttons 9 to K. One tap is the bid. Values not in the hand are disabled |
| Redeal | The bidder's four cards, why no bid is possible, who deals again |
| Your turn | "Your turn". Cards without a move are darker |
| Several moves | While dragging: the results side by side at the place. After a tap: one button per result and a cross, in the place of the turn bar |
| Hint | The light bulb marks a good move, says why, and "Play it" plays it. It knows only what the player can see. Can be switched off |
| Tip | First time only: one line in the turn bar, closed with a cross. Rules starts with how cards are moved |
| Messages | The ten messages and four faces between the table and the turn bar. One tap sends and closes. After three in ten seconds: "Please wait a moment" with a countdown |
| Bubble | On the plate of the player who speaks, for 2.5 seconds. The screen reader says "[Name] says: [message]" |
| Not allowed | A line that says why, for example "Keep this K: you own the K house" |
| Menu | Continue game, Rules, Home, Restart, Concede, then the settings. A game on this phone stands still; an online game goes on. A lesson has no Restart or Concede |
| Coins | Online with an entry: coins fly from every player to the middle with the prize, at the end to the winners, and the total counts up |
| House | The last cards that make it, at most four |
| Tap a house | All its sets, owners and points |
| Seep | Banner with the bonus, confetti for your own team |
| Deal over (baazi) | Card points, seeps, total, lead bar to 100. Sideways the lead bar stands beside the points; title and buttons never leave the screen |
| Result | Winner, reason, coins won or lost, new balance, every deal, whether the shuffle check passed |

**Leaving:** Back closes a dialog, page or chosen card first, then opens the menu. Home, and Back on the deal summary, ask "Continue game / Home" and save the match. Back on the home page asks "Continue game / Exit". Restart and Concede ask too, because they count as a loss.

**New version:** asked from Google Play at launch and on coming back. Shown on the home page only, never during a match or in a room: "Update available" with what is new (from the server, else a general line), Update now and Later. Later keeps quiet for three days. The download runs during play, then "Restart now". A critical version (priority 4 or 5) covers every page with Update now only; Back leaves the app. No answer from Google Play, no connection, or the newest version: nothing is shown.

**Settings:** name and colour; language (also of other players' messages); dark or light look; table (five colours, dark look only) and card back; large text; hints; ask before free choices; speed; sound, vibration, notifications, four-colour cards, less motion; the under-9 rule; hidden players; privacy policy and terms.

**Pass and play:** "Pass the phone to ..." covers everything before another person's cards appear; the next player stands on the card table. Leaving the app hides them at once.

**Online:** a ring runs out with the 30 seconds of a turn; the last 10 are counted down in words. After two missed turns a bot plays until the player returns. Connection lost: a red line, and the game goes on when it is back. Leaving asks first and names the coins that are lost.

**Never shown online:** other players' cards and coins, and network addresses.

## Checked by tests
Texts fit in four languages, both looks, upright and sideways, normal and large; no button is smaller than 48dp; nothing overlaps at any turn; the keyboard never covers the field; Back closes one thing at a time.
