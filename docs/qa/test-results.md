# Test results (24 December 2026)

Version 1.0.0 (1). PC: Windows 11, 24 cores. Phones: two Android emulators (Pixel 10 Pro images). **No real phone was available.**

## Automatic tests

| Suite | Result |
|:--|:--|
| Rules, bots, saving (`Seep.Core.Tests`) | 167 passed, 0 failed |
| Server (`Seep.Server.Tests`) | 77 passed, 0 failed, 4 skipped (combinations with more people than seats) |
| Screens in Unity (`Seep.PlayTests`), four languages, 320x568 to 800x1280, one full online match on the real server | 31 passed, 0 failed |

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
- **Known limit:** a Hard bot thinks about 6 ms per move on this PC and the server handles one thing at a time. Hundreds of tables with bots at once were not tested and could slow it down.
- Docker image: starts, runs without root rights, `/health`, `/privacy`, `/delete` answer.

## Store bundle (debug key, `Builds/seep-check.aab`)

35.8 MB, min SDK 26, target 36, only arm64, all libraries for 16 KB pages, no advertising ID. Permissions: INTERNET, ACCESS_NETWORK_STATE, VIBRATE, POST_NOTIFICATIONS, WAKE_LOCK, Firebase receive.

## Not tested

- A real phone: speed, memory, battery, sound, feel of the vibration
- Notifications through the real Firebase, and Facebook login with a real Meta app (both only against stand-ins)
- The server on EasyPanel with a domain and https
- A bundle signed with the owner's upload key, and anything in the Play Console
