# Easy to play Research

2026-12-27, SEEP-54. Scope: what makes a touch card game easy, and what today's Seep app and the first mockups miss. The owner rates the current design 0 of 10 and says it needs too many taps.

## Executive Summary
- **Let the drop be the move.** Letting go of a card plays it. The game asks only when the drop can mean two things. In 300 simulated deals (14,400 turns) 88.3% of the turns needed no question, and 98% of the questions had only two answers.
- **One tap from opening the app to a table.** Today it takes four before the first card.
- **One fixed line talks to the player** (turn, choice, reason, hint). Nothing is ever drawn over cards.
- **Show the result before the finger lifts:** what glows is legal, and a label on the card says "House 10" or "Pick up K♦".
- **Never lose a seat to a bad connection.** It is the loudest complaint about other Seep apps.

## Current State
| Task | Taps today | Where |
|:--|:--|:--|
| Open the app, first card against bots | 4: Play solo, Start, a number, Bid | `MenuScreens.cs` `SetupScreen.Start`, `GameScreen.cs` `ShowBidding` |
| Open the app, quick game online | 2, and the bid needs 2 more | `OnlineScreens.cs` `ShowLobby` |
| Play one card | a drag **and** a tick, or 3 taps | `GameScreen.cs` `Drop`, `Offer` |
| Friend's room, two people and two bots | Play online, Room, Bot, Bot, Share, Start; the friend also taps Ready | `OnlineScreens.cs` `ShowRoom`, `RoomSeatView` |
| Next game after an online result | 2: Continue, Quick play | `ResultScreen.cs` `Build` |
| Daily coins | 1 on a separate page | `OnlineScreens.cs` `Reward` |

Other faults seen in the owner's video: a three-line text in a 56dp row; the placed card covers the card under it; the hand changes from two rows to one at once; owners are shown by one letter.

## Industry Practices
| Practice | Source | Limits |
|:--|:--|:--|
| Drag a card straight onto the table to take or build | [Kasino, release notes](https://apps.apple.com/us/app/kasino-card-game/id6748325709) | Same family of game (Cassino) |
| Buttons show the legal plays for the table cards that are selected | [Cassino touch interface](https://psellos.com/cassino/touch-interface.html) | Tap only |
| Do not confirm routine actions; people stop reading the questions | [Nielsen Norman Group](https://www.nngroup.com/articles/confirmation-dialog/) | Undo is preferred, but cannot take back a move [others have already seen](https://wiki.mozilla.org/UsabilityDesignPatterns/UndoNotConfirmation) |
| Everything that is dragged also works with taps | [WCAG 2.5.7](https://www.w3.org/WAI/WCAG22/Understanding/dragging-movements) | |
| Start without several menu levels; never use colour alone; readable default text; adjustable speed | [Game Accessibility Guidelines](https://gameaccessibilityguidelines.com/) | |
| Small targets are hard for older players, who often tap beside them | [Hourcade](https://course.khoury.northeastern.edu/csg170/ssl/hourcade06.pdf), [McGill](https://escholarship.mcgill.ca/downloads/6108vh322) | Older devices, and not card games |
| Teach while playing, one thing when it is needed, and let the player repeat it | [Apple](https://developer.apple.com/app-store/onboarding-for-games/), [Roblox](https://create.roblox.com/docs/production/game-design/onboarding-techniques) | |
| Do not shrink the pieces to fit more in | [Hearthstone UI talk](https://gdcvault.com/play/1022036/Hearthstone-How-to-Create-an) | Read in second-hand summaries |
| A lost player keeps the seat, a bot plays until they return | [Tempest Rising](https://support.saber.games/hc/en/tempest-rising/articles/october-7-2025-hotfix-16), [grace windows](https://crux.supercraft.host/blog/player-reconnection-and-session-resumption/) | Our server already does this |

**Other Seep apps.** Reviews complain about lost connections and quitting partners ([VoidEdge](https://play.google.com/store/apps/details?id=com.vjdj.seep)), bots that are not marked and coins taken ([Octro](https://play.google.com/store/apps/details?id=com.octro.sweep)), "rigged" cards and adverts ([Seep King](https://play.google.com/store/apps/details?id=com.sirragames.seepking)). The apps were not installed, so how they play was not seen.

**Direction of play.** [Pagat](https://www.pagat.com/fishing/seep.html) and [Cats at Cards](https://catsatcards.com/Games/Seep.html) both describe Seep as anticlockwise. The owner wants clockwise; the ticket decides.

**Ready messages in several languages.** Send the number of the message and let every phone show its own text. A player describes [chess.com](https://www.chess.com/forum/view/help-support/disable-automatic-translation?lc=1) doing this; no official source was found. It needs no language choice when sending and no translation on the server.

**Safety.** Google Play asks for [reporting and blocking inside the app](https://support.google.com/googleplay/android-developer/answer/9876937), with a clearly named report button; Apple's [guideline 1.2](https://developer.apple.com/app-store/review/guidelines/) asks for reporting, blocking and a timely answer.

## Comparison
| Dimension | Today | Good practice | Gap | Severity |
|:--|:--|:--|:--|:--|
| Playing a card | drag and tick | the drop plays | 12 needless taps per deal | High |
| Starting | 4 taps | 1 tap | setup page in the way | High |
| Building in steps | one jump, "1/3" to cycle | cards join one by one with the total | cannot do 2 + 2, then 6 | High |
| Reasons | toast over the table | own place, with what to do instead | covers cards | High |
| Turn | thin ring | large, in one fixed place | easy to miss | High |
| Help while playing | rules page | a hint with its reason | missing | High |
| Friends and bots | add each bot by hand | empty seats fill themselves | 2 to 4 taps | Medium |
| Reconnecting | red line | say the seat is safe and who plays | unclear | Medium |
| Text size | fixed | large text option | missing | Medium |

## Recommended Changes
| # | Change | Files | Effort | Risk |
|:--|:--|:--|:--|:--|
| 1 | Drop plays when it is clear; otherwise one tap on one of the named moves. Setting "Ask before every move", off | `GameScreen.cs`, new `MoveDraft.cs` | M | A slip cannot be taken back: show the result on the card while dragging, and dropping on the hand cancels |
| 2 | Home starts a game with one tap, with the last choices; a bid is one tap | `MenuScreens.cs`, `App.cs`, `GameScreen.cs` | M | Rare options move into one sheet |
| 3 | One fixed line above the hand for turn, choices, reasons and hints | `GameScreen.cs`, `App.uss` | M | Long Hindi and Punjabi texts |
| 4 | Cards join in a stack that shows its total | `GameScreen.cs`, `TableLayout.cs` | L | Must hold for every rule: test 100,000 positions |
| 5 | Hint with a reason | `Core/Bots` | M | Must use only what the player can see |
| 6 | Empty seats fill with bots at Start; a friend who joins is ready | `Hub.cs`, `Room.cs`, `OnlineScreens.cs` | M | Coin limits for bot tables stay |
| 7 | Play again and next deal without going through the lobby | `ResultScreen.cs`, `ResultScreen.cs` `DealSummary` | S | |
| 8 | Large text option, dark look (default) and light look | `App.uss`, `Art.cs` | M | |

**Recommended:** all eight, in this order. **Rejected:** keeping the tick with a larger button (still a tap per card); undo after a move (others have already seen it online); a list of moves (the owner refused it before).

## Open Questions / Risks
- The three videos on SEEP-54 show our own app. No video of another game has been added.
- Google Play restricts [simulated gambling](https://support.google.com/googleplay/android-developer/answer/9877032). Our coins cannot be bought or cashed out; the owner has to answer the rating questions.
- iPhone cannot be built or tested on this Windows PC.
- A rating of 9 or 10 can only come from people who play it. Tap counts and tests are a stand-in.

## Sources
Linked where they are used. Read as search extracts on 2026-12-27, not as full pages, unless they were already in [docs/research.md](../../docs/research.md).
