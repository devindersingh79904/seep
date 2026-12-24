# Seep: full work brief

You are building **Seep** (Sweep / Sip), an Indian card game for Android, in Unity C#. Work through every ticket in Jira project **SEEP** (site `devindersingh79904.atlassian.net`), SEEP-2 to SEEP-27, in order. The epic is SEEP-1.

## Ground rules
- Work only in this folder, `C:\Users\devin\Documents\seep`. It is a separate project from Bhabhi.
- `C:\Users\devin\Documents\bhabhi` is a finished sister game: **read only**. Reuse its structure and generic code (logging, save, audio, haptics, settings) by copying it here and renaming. Leave no Bhabhi names, icons or package IDs. Do not change Jira project BHABI.
- Move each ticket through its statuses as you work and **stop at In Review. Never move a ticket to Done**; the owner does that.
- On each finished ticket, add one short comment: what was made, where it is, test results, what is still open. Say plainly what was not tested.
- Do not start game code until steps 1 to 3 below are finished. Create the Unity project (SEEP-8) first, then write code inside it.
- Git: SEEP-8 may run `git init`. Ask the owner before the first commit and before any push.
- Never create or commit signing keys, publish to Google Play, or enter Play Console details. Those are owner steps: prepare everything and list what the owner must do.
- Other apps' screens are reference only. The UI must be original, clean and easy to use. Copy no assets or branding.
- Everything works offline. No online multiplayer, coins or betting.

## Where things stand
| Ticket | Jira status | State |
|:--|:--|:--|
| SEEP-2 rules research | Research | Research done (below). `docs/research.md` not written yet |
| SEEP-3 competitor research | Research | Research done (below). Not written up yet |
| SEEP-4, SEEP-5 UI design | UI Design | 19 screens generated. **Not reviewed yet.** `DESIGN.md` and `docs/ui-spec.md` not written |
| SEEP-6 to SEEP-27 | Draft | Not started. **Descriptions still have the older rules** |

## Do this first
1. Write `docs/research.md` from the findings below, with sources. Re-check anything you doubt at the source.
2. Update the descriptions of SEEP-1, SEEP-2 and SEEP-4 to SEEP-25 wherever they conflict with "Confirmed rules", "Game options" or "Fair bots" below. Keep their layout (Goal, Acceptance Criteria, Edge Cases) and quote the new rule. Tickets that say "4 players only" must now cover 2 and 4.
3. Review every design image in `artifacts/design/new/` one at a time against the checklist below, fix faults in Stitch, download the final versions, then write `DESIGN.md` and `docs/ui-spec.md`.
4. Continue with SEEP-6, then SEEP-7 onwards.

## Game options
- **Players:** 2 or 4. Four players are two fixed partnerships, partners opposite. Two players have no partner.
- **Match:** **Normal** is one deal, higher score wins, equal is a draw. **Baazi** carries the score difference from deal to deal until one side leads by 100.
- **Houses:** **Multiple House** has no limit. **Fix House 2** allows at most two houses on the table; a move that would make a third is not legal, but raising, cementing and adding to existing houses is.
- **Modes:** solo against bots, and family pass-and-play on one phone.

## Confirmed rules
Main source: https://www.pagat.com/fishing/seep.html. Also https://gamerules.com/rules/seep-card-game/, https://bhoos.games/seep/, https://seep-website.pages.dev/how-to-play.html, https://cardsharpers.github.io/cardsharpers. Several of these appear to borrow from Pagat, so do not count them as fully independent.

Unchanged from the owner's rules: anticlockwise play; capture values A=1 to K=13; card points (spades at face value = 91, other aces 1 each, 10♦ = 6, total 100); houses 9 to 13; seep 50, or 25 on the first play, 0 on the last play; cards left at the end go to the side that captured last.

**Where the sources differ from the owner's first rules:**
1. **Deal order.** The bidder gets 4 cards, bids, the 4 table cards are opened, and the bidder **plays the first turn before the rest is dealt**. The bidder then has 11 cards and the others 12. A deal is still 48 plays.
2. **Capture is compulsory.** If the played card is not used in a house, it must pick up everything it can: a matching house and every separate group of loose cards. It can only be thrown loose if it captures nothing. When groups share a card, the player chooses, but no further group may be left behind.
3. **Raising a house** ("breaking") uses one card from the hand, never a table card. Any player **except its owner** may do it, including the partner. They must hold a card of the new value and become the owner. Pakka houses cannot be raised.
4. **Building** needs your own card of that value; a partner's card does not count. Exception: you may cement or add to a house your partner owns without holding its card, and you do not become an owner.
5. **Same value joins.** There is never a second house, or a loose card, of the same value as a house. When a house is made or raised, loose cards or groups worth its value join it and make it pakka.
6. **Ownership.** Adding to or cementing an opponent's house makes you a second owner, and you must hold its card. Every owner keeps a matching card until the house is picked up or raised. To cement your own house with a matching card you need two of them.
7. **First turn.** The bidder builds the bid house, captures with a bid card, or throws a bid card, which is allowed only if it captures nothing.
8. **Redeal.** No card of 9 or more among the first 4: cards are shown, and the same dealer shuffles and deals again.
9. **Next dealer.** The dealer is always from the side that is behind. If the dealer's side is behind or level, the same dealer deals again. If it is now ahead, the deal passes to the right. After a baazi it goes to the partner of whoever would have dealt.
10. **After a baazi** the lead resets to 0.
11. **Under 9 points.** In Baazi, a side scoring fewer than 9 in a deal loses the baazi at once. The owner's rules did not have this, so make it a setting (default on) and ask the owner to confirm it.

**Two players** (Pagat): four hands of 12, two of them kept face down. Same bid and first turn. After both have played their first 12 cards, loose cards stay on the table, each player takes a second hand, and play goes on in turn. There is no second bid. The last play of the deal is play 48.

**Decisions we made because the sources are silent:** loose cards that add up to an existing house's value may stay loose when the player just throws a card; the baazi lead is checked at the end of a deal; bonuses count towards the 9 points.

**Checked:** a throwaway script played 16,000 random 4-player Multiple House deals with these rules. Every deal totalled 100 card points, nobody was ever without a legal move, no house was left at the end, and at most 11 items and 5 houses were on the table. **Not checked:** 2 players and Fix House 2. Cover both in SEEP-22 and SEEP-23.

**Known variants, not in version 1:** 30-point Punjab game (10♦ = 12, 9♠ = 9, 2♠ and aces 1 each, most cards 4); 10♦ = 2 with 4 points for most cards.

## Fair bots
- A bot never sees another player's hand, the face-down cards or the undealt cards. Give the bot code a public view object that does not contain them, and test that.
- It decides only from its own cards, the table, the played cards and the public game history.
- It reasons like a person. Example: three Kings have been played, so it knows the fourth is still in play, but **not who holds it**.
- It may use what the game shows openly: the owner of a 13 house must hold a King. It must not guess hidden cards, such as "the player has no King, so the opponent must have it".
- Easy, Medium and Hard differ in how well they use public information, never in access to hidden cards. Shuffles are never adjusted for or against the player.

## Competitor findings (Play Store, India listing, checked 2026-12-24)
| App | Rating | Installs | Notes |
|:--|:--|:--|:--|
| Seep by Octro | 3.1 (22K) | 1M+ | Online, ads, purchases, chips. Complaints: unfair cards, chips taken |
| Seep King (Sirra) | 3.9 (10K) | 100K+ | Online, coin stakes, ads. Complaints: "rigged" cards, weak random partners |
| Seep (Mobilix) | 4.3 (2.5K) | 100K+ | Offline, coins, ads. Complaints: weak bots, bots break the pick-up rule |
| Seep (VoidEdge) | 4.2 (1.6K) | 100K+ | Online 2 and 4 player, ads. Complaints: many ads |
| Seep (Jais Cheema) | 4.2 (643) | 50K+ | Offline and rooms. Complaints: long ads, no tutorial, hard to sort hand |

Many small newer apps (Keeda, YDH, Xcape, Dhrivo, Seep Ghar, Seep Pro and others) already offer offline play, three bot levels or no ads, so those alone are not unique. Recommendation for owner approval: free, no ads and no coins at launch; stand out with visibly fair bots, a playable tutorial, clear house display and explained moves; perhaps a one-time theme purchase later.

## Design
- Stitch project `4911958030759536848`, design system `assets/10687771721386875971` ("Peacock Felt & Gold"): background `#06262D`, felt `#0C4A56`, panels `#0A3540`, outline `#1D6470`, gold `#F5C443`, text `#FFFDF8`. Your team is gold with a circle, theirs is lavender `#CDBBFF` with a diamond. Use Poppins in the app, as Bhabhi does.
- Images are in `artifacts/design/new/`. Screen IDs are in `artifacts/design/new/screens.txt`.

**Review checklist:** every card is real, unique and legal for the scene; totals are right; nothing overlaps or is cut off; seats are never covered; hand cards are readable; touch targets are at least 48dp; text contrast is at least 4.5:1; normal and pakka houses are clearly different; no invented text, coins, ads or bottom bar; it fits 360x640dp. Settings must keep the "Under 9 points" switch, and How to play must cover 2 players, Normal/Baazi and Fix House 2.

Still to design: baazi lost, 2-player setup, 2-player second half, privacy policy page, tutorial step.

Known fault: `splash.png` came out in desktop size (2560x2048). Make it again as a 390x844 phone screen.

## Every ticket, and what must exist when it reaches In Review
Read the full ticket in Jira as well. If a ticket and this file disagree, this file wins: correct the ticket.

| Ticket | Work | Result |
|:--|:--|:--|
| SEEP-2 | Rules, variants, mobile card UX | `docs/research.md`: confirmed rules, differences from the owner's rules, every open question in the ticket answered, sources |
| SEEP-3 | Competitors and monetisation | Same file: app table, feature comparison, review themes, recommendation for the owner |
| SEEP-4 | Screens outside the table | Splash, home, solo and family setup, deal summary, baazi won and lost, score, settings, how to play, resume, privacy shield, privacy policy; `DESIGN.md`; asset list with licences |
| SEEP-5 | Table screens | Bidding, redeal, normal turn, choose move, crowded table, blocked move, house details, seep, 2-player first and second half; `docs/ui-spec.md` with states, copy and Stitch IDs |
| SEEP-6 | Docs | `docs/game-rules.md` (states, moves, worked examples, scoring sheet, 2 players, Fix House 2, fair bots), `docs/architecture.md`, `docs/logging.md`, `docs/INDEX.md` |
| SEEP-7 | Tutorial and rules text | Rules text in every language, scripted tutorial deals that run on the real engine; finish the playable part once SEEP-18 exists |
| SEEP-8 | Unity project | Same Unity version as Bhabhi (6000.7.1f1), Android, IL2CPP, ARM64, portrait, min SDK 26, target SDK 36 or the current Play requirement, package `com.devinderpanesar.seep` (confirm with the owner), assemblies `Seep.Core`, `Seep.UI`, `Seep.Persistence`, `Seep.Audio`, `Seep.Haptics`, tests, logger, `.gitignore` |
| SEEP-9 | Cards and deal | Deck, capture values, points, seeded shuffle, 2 and 4 seats, deal in stages, second hands for 2 players |
| SEEP-10 | Bidding | Legal bids, redeal, first turn before the rest is dealt |
| SEEP-11 | Capture and throw | Compulsory capture, choice between overlapping groups, legal move list, reason codes |
| SEEP-12 | Houses | Build, raise, cement, add, automatic joining, one or two owners, kept card, Fix House 2 limit |
| SEEP-13 | Seep | 50 / 25 / 0 bonus, last capture takes the leftovers |
| SEEP-14 | Scoring | Deal score, Normal result and draw, Baazi lead, under 9 setting, reset, next dealer |
| SEEP-15 | Match engine | One state machine for all options, ordered events, 48 plays, 52 cards checked after every move |
| SEEP-16 | Bots | Easy, Medium, Hard, as opponent and partner, fair view object, test proving that changing hidden cards never changes a bot's move |
| SEEP-17 | Game screens in Unity | All designed screens built and connected, 2 and 4 player tables |
| SEEP-18 | Interaction, animation, sound | Bid, choose move, blocked move reasons, seep animation, card sounds with a free licence |
| SEEP-19 | Family pass and play | 2 humans in 2-player games, 2 to 4 humans in 4-player games, bots fill other seats, privacy shield |
| SEEP-20 | Score, save, resume | Statistics, deal and match results, concede, restart, save after every move, resume from any state |
| SEEP-21 | Settings | Language, theme, sound, vibration, move hints, confirm before playing, speed, reduce motion, under 9 switch, privacy policy |
| SEEP-22 | Unit tests | Table linking each rule to its tests, no gaps |
| SEEP-23 | Simulations | 10,000+ matches across all options, bot level comparison, UI tests of a full deal |
| SEEP-24 | Devices and bug bash | Small, tall and tablet screens, performance numbers, airplane mode, bugs raised in Jira as Bug and fixed |
| SEEP-25 | Store assets | Icon, screenshots, 1024x500 graphic, listing text, privacy policy, content rating and Data Safety answers |
| SEEP-26 | Release build | Release AAB checks and a written release and test plan. Signing, uploading, testers and rollout are owner steps |
| SEEP-27 | After launch | Monitoring checklist and review reply drafts. It cannot be completed before launch: leave it in To Do and say so |

## Quality bar
- Rules live in a pure C# core with no Unity types, tested from the command line. The UI holds no rules.
- Every rule has a passing and a rejecting test. Each deal totals 100 before bonuses. Run at least 10,000 bot matches across 2/4 players, Normal/Baazi and both house options, with no stuck games and all 52 cards accounted for.
- Test on an Android emulator, and on a phone if one is connected. State which was used.
- Follow the logging format in the Bhabhi `docs/logging.md`.

If a tool or login is missing, or a rule is still unclear, finish what does not depend on it, then ask one clear question.
