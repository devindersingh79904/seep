# Test results (24 December 2026)

Version 1.0.0 (1). PC: Windows 11, 24 cores. Phones: two Android emulators (Pixel 10 Pro images). **No real phone was available.**

## Automatic tests

| Suite | Result |
|:--|:--|
| Rules, bots, saving (`Seep.Core.Tests`) | 175 passed, 0 failed |
| Server (`Seep.Server.Tests`) | 79 passed, 0 failed, 4 skipped (combinations with more people than seats) |
| Screens in Unity (`Seep.PlayTests`), four languages, 320x568 to 800x1280, one full online match on the real server | 31 passed, 0 failed, **before** the change below |

**Added later the same day:** terms and conditions, Google login, bots thinking in the background. Rule and server tests ran with these changes. The app code compiles against the Unity libraries, but the screen tests, the APK and the emulator were **not** run again: Unity had no licence, because Unity Hub was no longer on the PC.

**Repeated in the evening on the pushed version (a34e999):** all rule tests (175, now with the 8 long bot-match tests, which the earlier total of 167 left out) and server tests passed. 1,200 more bot matches (3,938 deals) finished cleanly. 300 players with three bots each on a fresh server build with 2 processors: no server errors, 99% of answers within 29 ms. Unity still had no licence, and the Android emulator was no longer on the PC either, so the screen tests, the APK and the emulator are **still open** for this version.

## 28 December 2026, fourth version: real cards, lifting and throwing (SEEP-54)

Automatic: 138 of 138 screen tests (online ones against a local server), 201 of 201 rule tests, 82 server tests (4 skipped). Picture: `artifacts/SEEP-54/proof/real-cards.jpg`.

On the emulator (Android 16, 1080x2400), builds 70 and 71, installed over build 69:

| Checked | Result |
|:--|:--|
| Update over an older build | Saved game kept |
| Card held, swung, put back; flick out of the hand | Leans and casts a shadow; the flick throws it |
| Turn sideways and back during a game | Hand keeps its size (was a bug) |
| Offline deal to the result page | Points add up to 100 |
| Lesson opened and left | Offer is gone (was a bug) |
| Online: daily reward, search, game, messages, leave, room with code | Works, the coins are right |
| Internet lost during an online game | Clear message, the game goes on where it was |
| 3-button navigation; light look, Hindi, large text, four-colour cards together | Works |
| Crash log | No crash of the app |

Found and fixed: pips cut by the corner letter, "1 cards", no Claim button in the daily reward panel, Hindi name clipped sideways.

Not tested: a real phone, an iPhone, the live server, a room with a second person, how smooth it is on a slow phone, a Hindi or Punjabi reader, the older bugs R02, R03, R04 and R10 by hand on this build (their tests pass).

## 28 December 2026, third version: setup, score, rules, account and coin history redesigned, quick drags (SEEP-54)

| Suite | Result |
|:--|:--|
| Rules, bots, saving | 201 passed, 0 failed |
| Screens in Unity, with a full online match on a local server | 136 passed, 0 failed |

The server was not changed. New tests: setup, rules and score sideways, on 320x568, with large text and in both looks; changing players and swapping partners on the setup table; the account page, its name and its history; a quick flick still drags the card (this test fails without the fix).

**Found on the phone and fixed:** a drag was lost when the finger left the card within one frame, for example in a quick flick or after holding the card still. The card now holds the finger from the first touch.

**By touch on one emulator (Android 16, 1080x2400), test build against a local server:** score, all rules, setup for pass and play, the sheet for a player, a new solo game, a card held and then flicked onto another one, a throw with one tap, online account, a new name with the keyboard open, coin history. A pass and play game was started, but its screen cannot be photographed there, because the app blocks screenshots to protect the hands.

**Still not tested:** a real phone; iOS (needs a Mac); this version against the live server; the Hindi and Punjabi texts by a native speaker.

## 28 December 2026, second version: drag and drop rebuilt, new home, room and result pages (SEEP-54)

| Suite | Result |
|:--|:--|
| Rules, bots, saving | 201 passed, 0 failed |
| Server | 82 passed, 0 failed, 4 skipped as before |
| Screens in Unity, with a full online match on a local server | 129 passed, 0 failed. In the last parallel run `AnOrdinaryUpdateCanWait` failed, because the runs share their saved settings; it passed when run alone |

New tests: letting go on the left or right side chooses between two meanings; table cards can be put together; at most four cards of a house are drawn; just below a house is the felt. Four rule tests check the words of a move and were changed with them ("Build house 10" instead of the sum).

**By touch on one emulator (Android 16, 1080x2400), test build against a local server:** the 10 on the 10 house, let go on the right: pakka at once, no tap; a refused drop shakes and says why; a table card dragged on another one; online: search, bots join, deal, the game goes on by itself after the app was closed. Screen recording of a drag: 60 pictures a second.

**Found on the phone and fixed:** a card let go on the empty felt just below a house was refused, because it touched the owner's name; online, a played card slid back towards the hand until the server answered; after a match that ended while the app was closed, every online button stayed grey; the question "Leave the room?" stayed open over a match that had started; "Free seat" was cut off in the room. The last four were checked by eye, not by an automatic test.

**Still not tested:** a real phone; iOS (needs a Mac); the Hindi and Punjabi texts by a native speaker.

## 28 December 2026: partners opposite, undo, prize coins (SEEP-54)

| Suite | Result |
|:--|:--|
| Rules, bots, saving, with the 100,000 random positions | 201 passed, 0 failed |
| Server | 82 passed, 0 failed, 4 skipped as before |
| Screens in Unity, with a full online match on a local server | 125 passed, 0 failed |

**By touch on one emulator (Android 16, 1080x2400), test build against a local server:** offline deal; a drop with two meanings asks, the cross takes it back; a refused drop names the reason; online: prize choice, 15 seconds of searching, bots, coins to the table, deal; a pickup taken back with Undo and then played (the server got one move, after the undo time); the bots finished the deal for the absent player; sideways. The recording of the deal: 60 pictures a second, the longest gap 37 ms. Pictures and videos: `artifacts/SEEP-54/proof/revamp4-*`.

**Found on the phone and fixed:** the deal summary was cut off above and below sideways; a house that does not fit let the table shine through; a broken word in the summary with large text.

**Still not tested:** a real phone; iOS (needs a Mac); the live server with this version; the Hindi and Punjabi texts by a native speaker.

## 27 December 2026: the whole game redesigned (SEEP-54)

| Suite | Result |
|:--|:--|
| Rules, bots, saving | 201 passed, 0 failed |
| Moves, 100,000 random positions | The table and the rules agree every time: 138,320 legal moves accepted, 489,956 others refused; 82,998 drops decided at once, 5,223 asked |
| Server | 82 passed, 0 failed, 4 skipped (combinations with more people than seats) |
| Screens in Unity: every seat, 320x568 to 800x1280, upright and sideways, four languages, both looks, large text, a full online match on a local server | 110 passed, 0 failed |

**By real touch on two emulators (Android 16, 1080x2400), test build against a local server:** a full offline deal and a full online deal to the result page; coins after a win 10,000 - 500 + 1,000 = 10,500 and after a loss 9,500; two people and two bots in one room, joined by code; a message from phone to phone; app killed and back in the match; server stopped, restarted, both phones back in the match; sideways play; drag, hint, messages, daily reward.

**Found on the phones and fixed:** the code box stood behind the keyboard; the keyboard stayed open after joining; the first tips covered the light bulb; "Save and go home" asked again; player plates in the wrong place after passing the phone; squashed text on the home page sideways and in Hinglish; "Tumhari baari" cut off with large text.

**Build check:** a copied `Library` folder gave an app that stayed blank although Unity reported success. The build now fails in that case.

**Also by hand on the emulators:** light look, Hindi, Punjabi, large text at the first start, the reason after a wrong move, the wait after three messages, an English message read in Hindi, report and block (both stored by the server, messages of a blocked player stay away).

**Still not tested:** a real phone; iOS (needs a Mac); the live server with this version; the Hindi and Punjabi texts by a native speaker.

## 25 December 2026: table redesign, in-app update, release build (branch `seep-47-release-and-table`)

Unity and one emulator (Seep_Phone_1, Android 16, 1080x2400) were back on the PC, so everything left open above was run.

| Suite | Result |
|:--|:--|
| Rules, bots, saving | 188 passed, 0 failed |
| Server | 79 passed, 0 failed, 4 skipped as before |
| Screens in Unity, with a full online match on a local server | 59 passed, 0 failed |

**By real touch on the emulator, with an APK of this code:** Back on Home asks; menu while bidding; turning the phone (stays upright); gesture and 3-button navigation; update over the older version keeps score and game; drag onto a card that does not fit (says which card is missing); place with the tick; cross; drag a placed card to the pile; the tutorial's two drag lessons; the in-app update check without a Play Store (ends quietly).

**Found and fixed:** no Continue in the menu; the tutorial could give up a saved game; Back closed the app and left a game without asking; Back did nothing on the deal summary; the bid help kept the old language; "cannot be used together" hid the real reason; the first run of the release workflow on GitHub was cancelled after 20 minutes in the rule tests.

**Still not tested:** a real phone; an in-app update from Google Play (needs two versions on the internal track); the signed build on GitHub (needs the owner's secrets).

## 10,400 bot matches

`SEEP_SIM_MATCHES=1300`, with the final bots. 33,376 deals. No stuck game, all 52 cards accounted for after every move, 100 points in every deal before bonuses.

| | Matches | Deals | Longest | Seeps per deal | Ended under 9 |
|:--|--:|--:|--:|--:|--:|
| 2 players, Normal, Fix 2 | 1300 | 1300 | 1 | 0.87 | |
| 2 players, Normal, Multiple | 1300 | 1300 | 1 | 0.85 | |
| 4 players, Normal, Fix 2 | 1300 | 1300 | 1 | 0.41 | |
| 4 players, Normal, Multiple | 1300 | 1300 | 1 | 0.43 | |
| 2 players, Baazi, Fix 2 | 1300 | 4352 | 17 | 0.76 | 29 |
| 2 players, Baazi, Multiple | 1300 | 4373 | 19 | 0.76 | 28 |
| 4 players, Baazi, Fix 2 | 1300 | 9409 | 49 | 0.44 | 21 |
| 4 players, Baazi, Multiple | 1300 | 10042 | 67 | 0.43 | 25 |

A baazi between equally strong teams of four can become very long.

## Bot levels (matches won)

| | 2 players | 4 players |
|:--|--:|--:|
| Hard against Medium | 71.8% | 62.7% |
| Hard against Easy | 87.0% | 85.3% |
| Medium against Easy | 76.2% | 75.0% |

Bots decide only from what their seat may see; a test changes the hidden cards and expects the same move. Online bots play on Hard.

## On the emulators

| Check | Result |
|:--|:--|
| Shuffle, deal and first turns, solo and online | 60 frames per second; 99% of frames within 19 ms, 3 longer pauses in 12 to 14 s of recording |
| Cold start to the first picture | 0.6 to 1.0 s, then the Unity logo |
| Screens 720x1280, 1080x1920, 1280x2856, tablet 1600x2560 | Settings on all; table on all except the tablet |
| Moves: legal choices, house, refused card with the reason | Works |
| Sound and vibration off | Stay off after a restart; no vibration was sent. Nobody listened to the sound |
| Airplane mode | Solo works; online page says so |
| App killed or updated | Solo and online match go on where they stopped |
| Two phones: room, share link into a closed app, ready, start, bid | Works. The rest of the match was played by the server, because both phones stayed idle |
| Connection lost during a match | Message, automatic return |
| Quick game and coins | 10,500 - 500 + 1,000 = 11,000 |
| Server restarted with a new version | Players and coins kept |
| Memory | 477 MB, with ARM code translated on a PC. Measure again on a phone |

Found and fixed: SEEP-42, 43, 44, 45.

## Server

- 500 people at once for 60 s: 13,250 requests, 0 errors, half answered within 15 ms, 99% within 187 ms, 109 MB memory. This was before the final bots, and no bots played.
- 300 people for 40 s, each at a table with three bots, server limited to 2 processors of this PC:

| | Requests | Half within | 95% within | 99% within | Longest |
|:--|--:|--:|--:|--:|--:|
| Bots thinking while everybody waits (before) | 3479 | 30 ms | 479 ms | 1168 ms | 1494 ms |
| Bots thinking in the background (now) | 3376 | 16 ms | 45 ms | 101 ms | 203 ms |

  When a bot has waited half a second for its turn to think, it plays on Medium. A rented server can be slower than this PC.
- Docker image: started without root rights and answered, before `/terms` was added. The same files were built and started again without Docker; `/health`, `/privacy`, `/terms`, `/delete` answer.

## Store bundle (debug key, `Builds/seep-check.aab`)

35.8 MB, min SDK 26, target 36, only arm64, all libraries for 16 KB pages, no advertising ID. Permissions: INTERNET, ACCESS_NETWORK_STATE, VIBRATE, POST_NOTIFICATIONS, WAKE_LOCK, Firebase receive.

## Not tested

- A real phone: speed, memory, battery, sound, feel of the vibration
- Notifications through the real Firebase, and Facebook and Google login with real accounts (all only against stand-ins)
- The server on EasyPanel with a domain and https
- A bundle signed with the owner's upload key, and anything in the Play Console
