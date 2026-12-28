# SEEP-54: plan, design gaps and feature checklist

2026-12-27. Research: [easy-to-play-research.md](../research/easy-to-play-research.md). Sources read: the whole ticket with its 5 comments, the 3 videos, 20 of the 38 "Revamp" and "Revamp2" screens in Stitch project `4911958030759536848`.

## Decisions
| Topic | Decision | Why |
|:--|:--|:--|
| Turn order | Clockwise on the screen: you, left, top (partner), right | The owner asks for it. Traditional Seep runs [anticlockwise](https://www.pagat.com/fishing/seep.html). The seat numbers and saved games stay the same; only the places on the screen change |
| Playing | A drop or tap that can mean one thing plays at once. Otherwise one tap on a named choice | Ticket; 88% of simulated turns need no question |
| Group rule | A card or group on the table that adds up to the house value has to go into the house | Already the rule in `game-rules.md`; it is why 4 on 6 beside a 10 makes `10 = (6+4) + 10` |
| Look | Dark teal of the Revamp screens is the default, light is a setting | The owner's latest message names the Revamp screens |
| Messages | The 10 texts of the ticket replace the 8 old ones. Only a number is sent; everybody reads the text in their own app language | Ticket. "Slow network" and "Play again" are no longer offered; old servers and apps still understand each other |
| Resume | One offline and one online game, each on its own tab | The server keeps a player in one room at a time |

"I have good cards" and "I have worst cards" tell the partner something about the hand. The ticket asks for exactly these texts, so they are in.

## Faults in the videos and their cause
| Video | Fault | Cause |
|:--|:--|:--|
| Full game | Redeal panel and bid banner over cards, seats and the status text | Panels are laid over the table without their own place |
| Full game | Dealt cards land on the players | The target of the flight is the picture itself |
| Full game | Score and names jump | Widths depend on the number shown |
| Online | Dropping 4♦ on 6♦ asks "4♦ + 10♦ + 6♦ · 3/3" and needs a tick | Moves are offered as a list; the label ignores the groups |
| Online | Instruction over "Your turn" | A sentence of three lines in a 56 px row |
| Online | Card returns with the wrong stacking (10♣ over 2♠) | It is added again as the last card of the hand |
| Online | Room page scrolls and jumps | The page is built again after every message and is higher than the phone |
| Online | "Waiting for players" cannot be read | The disabled button is drawn at 40% |

## Stitch screens made for the gaps
All in the same project, named `Revamp3 - …`; pictures in [stitch/](stitch).

| Screen | ID |
|:--|:--|
| Your Turn, 12 Cards | eb0a54b3bfed4e5cb9b7d540d0d78a9c |
| House 10 From 6+4 And 10 | fcde5832a1a44c9c95f34170af626fe6 |
| Hint With Reason | 389eb127fd0843e99bdc29fb334a3b8a |
| Message Picker And Bubble | fe26b4294fa14d9ab920315936ad6d5f |
| Message Wait State | dfa09ac8d8804262a77af855e5a25ea9 |
| Player Sheet Mute Block Report | 10ed50b41119468f8b53d980b476d80e |
| Report Reason | d08016ee3ab547afb77c20b5c311caf9 |
| Home Offline | 861698ee930e42f9a831e0a4dde6d2a1 |
| Home Online Connecting | 9dcff5064d884ef8b8acb0956b4ba3bc |
| Room Fits One Page | 9ff0faa632e14f1c9aa85404058ed2db |
| Finding Players | abb776544bfd44aaa1ca72a75b84fe40 |
| Reconnecting And Bot Plays | 002210ac03b74584895438a4de4011dd |
| Result Online With Coins | aa5f21409e704d958be462e32ddf1154 |
| Game Menu | 392a86f7ada4499892d56ba9de10578b |
| Settings Messages And Look | dcd42c55f005450c87a3b16f2c37abad |
| Light Look, Your Turn | 76bba01e561345339d508aa095f9e1c3 |

Not taken over from the pictures: a house of 6 (houses are 9 to 13), letter badges for owners, player plates that touch cards or are cut off, a room page wider than the phone.

## Feature checklist
Every feature that works today and has to work afterwards.

| Area | Features |
|:--|:--|
| Table | Drag, tap, drop on the own pile, sort by value or suit, house details, player details, bots' reactions, redeal, seep, confetti, second half (2 players), leftovers |
| Match | 2 and 4 players, one deal and baazi, any number of houses and two at most, under-nine rule, deal summary, give up, restart, save and continue |
| Shared phone | 2 to 4 people and bots, names, swapped partners, hidden cards at hand-over |
| Online | Guest account, login, delete account, quick play, entry tables, room with code, link and share, change seats, bots, ready, reconnect, turn time, bot for a lost player, fair-shuffle proof |
| Coins | Daily coins, refill, entry and prize, history |
| People | Messages, mute, block, unblock, report, player record |
| Help | Tutorial, rules, texts in English, Hinglish, Hindi and Punjabi |
| Settings | Language, table and card-back colours, speed, sound, vibration, notifications, four-colour cards, less motion |
| App | Update notice, push notice for the turn, back button, privacy policy, terms |

## Order of work
1. `MoveDraft`, labels with groups, hint with reason; fuzz test with 100,000 positions against `SlowRules`.
2. Table: places, turn arrow, bar, drag and tap, hand, houses, animations, landscape.
3. Pages: home with tabs, setup, room, results, settings, score, tutorial, help.
4. Server: bots at start, friends ready, messages, spam limit, report reasons.
5. Tests, both looks, four languages, the flows of the three videos on the emulator, two phones online, APK.

## Second round, 28 December ("Revamp4")
The owner rated the first result 2 of 10. What changed, and why:

| Before | Now |
|:--|:--|
| Three players in the top row, a long arrow | Partner opposite, opponents left and right, "Next" tag and small chevrons |
| A pickup could not be taken back | Preview while dragging, then 2.2 seconds of Undo |
| Dropping on empty felt could pick up | The felt only throws |
| Small cards, houses with sums | Two rows of large cards; houses with a value badge and the owner's name |
| Entry coins only as a number | Prize cards, coins fly to the table and to the winners |

Taps: solo game 1, online game 1, bid 1, any clear move 1 tap or 1 drag, a move with several meanings 1 more, undo 1.

| Screen in Stitch | ID |
|:--|:--|
| Revamp4 - Play Table Partners Opposite | 38c4b6ea1e9e4cd19467cafede0553b6 |
| Revamp4 - Drag Preview And Undo Pickup | 716e6815a49441538b367756bd0cc810 |
| Revamp4 - Prize Coins To The Table And Winner | 9019e6a78498466f891170f28a17bbee |

## Third round, 28 December ("Revamp5")
The owner: not user friendly, and dragging not good enough. The owner's example video was studied for its principles only; nothing was copied.

| Before | Now |
|:--|:--|
| Labels on every target, dimming, sentences while dragging | Only the place below the card turns gold, with a few words |
| The card was pulled towards targets | It stays under the finger and rests tilted on the place |
| Two meanings needed a tap on a button | Let go on the left or right side of the place (owner's idea); the buttons stay for tapping |
| Table cards could not be moved | They can be put together first |
| Houses in dark boxes with all cards | A fan of the last cards, four at most (owner's idea) |
| Table cards were sorted again after every move | They keep their order |
| Players in boxes | Pictures on the table with a fan of card backs |
| Home, room, result as lists of boxes | The same card table on all of them |

Taps: a move with several meanings is now one drag, without a further tap.

| Screen in Stitch | ID |
|:--|:--|
| Revamp5 - Home | bf005a2f151d41349ef62e3b9836614c |
| Revamp5 - Result | a3615248968548209e430d18d8888dc4 |
| Revamp5 - Drag with two choices | efeb36bbd6ce4ddd98532303cdde2705 |

## Fourth round, 28 December ("Revamp6")
The owner: redesign setup, score, rules and account too, and make offline proper.

| Before | Now |
|:--|:--|
| Setup: two boxes, a long form for names, scrolling | The table with the players in their places; a tap changes one; one line for each choice |
| Prizes in a box | Prizes on the table |
| Score: a form for the name, eight tiles with a gap, a large red button | You on the table with your win rate, six tiles, a quiet reset |
| Account: a sheet with seven buttons | A page like the score, with one row for the coin history |
| Rules: paragraphs | A picture made of cards for each rule, and short points |
| "Pass the phone": a bare page | The next player on the card table |

| Screen in Stitch | ID |
|:--|:--|
| Revamp6 - Setup | 4f10152aab57451292d278a0e49ddd14 |
| Revamp6 - Score and account | 209cb39b5a69465db6b8d82074d6413f |
| Revamp6 - Rules with pictures | f64d8ca33b064fcbb2744a41df072cff |
