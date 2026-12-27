# Seep Research (SEEP-2, SEEP-3)

Checked 2026-12-24. The rules as the code follows them: [game-rules.md](game-rules.md).

| Topic | Date | Report | Recommendation |
|:--|:--|:--|:--|
| Easy to play | 2026-12-27 | [easy-to-play-research.md](../artifacts/research/easy-to-play-research.md) | Letting go of a card plays it; one tap from opening the app to a table |

## 1. Sources

| # | Source | Covers |
|:--|:--|:--|
| S1 | [Pagat, Seep](https://www.pagat.com/fishing/seep.html) (main) | Everything, including two players, two-house limit and the 30-point game |
| S2 | [gamerules.com](https://gamerules.com/rules/seep-card-game/) | Agrees with S1 on every point below |
| S3 | [Bhoos](https://bhoos.games/seep/) | First turn before the deal is completed, owner cannot break own house, 50 / 25 seep |
| S4 | [seep-website (VoidEdge)](https://seep-website.pages.dev/how-to-play.html) | Forced captures, 50 / 25 / 0 seep |
| S5 | [cardsharpers](https://cardsharpers.github.io/cardsharpers) | Two-player mode, one house per value, 50 / 25 / 0 seep |

S2, S4 and S5 follow S1 closely, so they are **not fully independent**. Where only S1 and S2 speak (partner may raise, under 9, next dealer, reset), the evidence is really one source.

## 2. Confirmed rules, compared with the owner's first rules

Changed by the owner on SEEP-54: play is clockwise, although S1 describes anticlockwise play. Unchanged: capture values, 100 card points, houses 9 to 13, seep 50 / 25 / 0, leftovers to the last side that captured.

| # | Topic | First rules | Confirmed | Sources |
|:--|:--|:--|:--|:--|
| 1 | Deal order | Everyone filled to 12, then first turn | Bidder plays first, then the rest is dealt: 11 for the bidder, 12 for others | S1-S5 |
| 2 | Capture | "When nothing else is done" | Compulsory and complete. The player chooses only when groups share a card | S1, S2, S4 |
| 3 | Raising | By an opponent | By anyone except the owner, with one hand card only, holding the new value | S1, S2; S3 (owner may not) |
| 4 | Whose card | Open | Your own card. Adding to a partner's house needs none | S1 |
| 5 | Same value | Open | Joins and becomes pakka | S1, S5 |
| 6 | Owners | One | Adding to an opponent's house makes a second owner; all owners keep a card | S1 |
| 7 | First turn | Bid value must be used | Same; throwing only if nothing is captured | S1-S3 |
| 8 | Redeal | Thrown in | Cards shown, same dealer deals again. *S1 does not name the dealer; we keep the same one* | S1 |
| 9 | Next dealer | Open | Same dealer while behind or level, otherwise to the next seat (left); after a baazi, that player's partner | S1, S2 |
| 10 | After a baazi | Open | Lead returns to 0 | S1, S2 |
| 11 | Under 9 points | None | Loses the baazi at once. **A setting, default on, owner to confirm** | S1, S2 |

## 3. Open questions in SEEP-2, answered

| Question | Decision | Reason |
|:--|:--|:--|
| May the owner or partner raise a house? | Owner no, partner yes | S1, S2 |
| May a build rely on the partner's card? | No. Adding to the partner's own house may | S1 |
| Must a card capture if it can? | Yes, everything it can | S1, S2, S4 |
| May loose cards of a house's value stay loose? | A single card never. A sum may, after a throw | S1; the sum is our decision |
| Who deals next, and after a redeal? | See rows 8 and 9 | S1 |
| Is there a minimum score? | Yes, 9, as a setting | S1, S2 |
| Carry over or reset after a baazi? | Reset | S1, S2 |

**Our decisions where the sources are silent**
- Whenever a house is built, raised, cemented or added to, all loose groups worth its value join. S1 says they "may" be added when cementing; one rule for all four is easier to learn and play.
- The lead is checked only at the end of a deal. Seep bonuses count towards the 9 points.
- Two players have no partner, so after a baazi the player who would have dealt deals.
- If nobody captures in a deal, the leftovers go to the side that played last.

## 4. Variants and names

Names: Seep, Sip, Siv, Shiv, Sweep. *Ghar* = house, *pakka / pukka* = cemented, *kachcha* = normal, *baazi* = game to a lead of 100. Played in north India, Pakistan and the diaspora.

| Variant | In version 1? |
|:--|:--|
| Two players, four hands of 12 | Yes |
| At most two houses (Fix House 2) | Yes, an option |
| 30-point Punjab game: 10♦=12, 9♠=9, 2♠ and aces 1 each, most cards 4 | No |
| 10♦=2 with 4 points for most cards | No |

## 5. Mobile card UX

| Need | Pattern used |
|:--|:--|
| Several possible moves | Tap a card, then a short list in plain words with the cards highlighted. Never chosen silently |
| Loose cards and houses | Houses in their own row with value, owner and a lock for pakka. Tap to see the cards |
| Blocked move | Say which card and which house, not "illegal move" |
| Partners | Partner opposite; side shown by colour **and** shape |
| Bidding | Five fixed buttons, values not held are disabled |
| One phone | Full-screen shield with the last public moves; hands hidden when the app loses focus |
| One thumb | Hand, choices and confirm button in the lower half, for either hand |

## 6. Competitors (Play Store, India)

| App | Developer | Rating | Installs | Model | Main complaints |
|:--|:--|:--|:--|:--|:--|
| [Seep by Octro](https://play.google.com/store/apps/details?id=com.octro.sweep) | Octro | 3.1 (22K) | 1M+ | Online, ads, purchases, chips | Unfair cards, chips taken |
| [Seep King](https://play.google.com/store/apps/details?id=com.sirragames.seepking) | Sirra's Games | 3.9 (10K) | 100K+ | Online, coin stakes, ads | "Rigged" cards, weak random partners |
| [Seep](https://play.google.com/store/apps/details?id=com.eastudios.seep) | Mobilix | 4.3 (2.5K) | 100K+ | Offline, coins, ads | Weak bots, bots break the pick-up rule |
| [Seep](https://play.google.com/store/apps/details?id=com.vjdj.seep) | VoidEdge | 4.2 (1.6K) | 100K+ | Online, 2 and 4 players, ads | Many ads |
| [Seep](https://play.google.com/store/apps/details?id=com.needleapps.Seep) | Jais Cheema | 4.2 (643) | 50K+ | Offline and rooms | Long ads, no tutorial, hard to sort hand |

Names, IDs and ratings were seen again on 2026-12-24. Installs, rating counts and review themes are from the first check that day; the listing pages could not be opened again, so **"last updated" dates are missing**. Many smaller apps (Keeda, YDH, Xcape, Dhrivo, Seep Ghar, Seep Pro) already offer offline play, three bot levels or no ads.

| Feature | Octro | Seep King | Mobilix | VoidEdge | Jais Cheema | **Our Seep** |
|:--|:--|:--|:--|:--|:--|:--|
| Offline | no | no | yes | no | yes | **yes** |
| Two players | not seen | not seen | not seen | yes | not seen | **yes** |
| No ads, no coins | no | no | no | no | no | **yes** |
| Playable tutorial | not seen | not seen | not seen | not seen | no | **yes** |
| Pass and play | not seen | not seen | not seen | not seen | not seen | **yes** |

"Not seen" means the listing and reviews did not mention it; the apps were not installed.

| Review theme | What we do |
|:--|:--|
| "The cards are rigged" | Unbiased shuffle, bots cannot see hidden cards, and the game says so |
| Bots or partner play badly or illegally | One rules engine for everyone, three tested levels |
| Too many or long ads | None |
| No tutorial, unclear houses | Playable tutorial, value, owner and lock on every house, moves explained |

## 7. Recommendation (owner to approve)

**Free, no ads, no coins at launch.** Later perhaps a one-time theme purchase. This keeps the app offline and the Data Safety form at "no data collected". Ads would need internet, a changed privacy policy and a changed form.

| Must have | Later | Not planned |
|:--|:--|:--|
| 2 and 4 players, Normal and Baazi, both house options, fair bots, pass and play, tutorial, resume, four languages | Theme purchase, 30-point game, more languages | Online play, coins, betting, ads |

## 8. Play requirements (read 2026-12-24)

- New apps must target [API 36](https://developer.android.com/google/play/requirements/target-sdk) (since 2026-08-31).
- [16 KB memory pages](https://developer.android.com/guide/practices/page-sizes) are required for 64-bit apps targeting API 35 or higher.
- Personal developer accounts made after 2023-11-13 need a [closed test with 12 testers for 14 days](https://support.google.com/googleplay/android-developer/answer/14151465) before production.
