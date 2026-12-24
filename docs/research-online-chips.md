# Research: Online Rooms, Login and Play-Money Chips

All web pages were seen on 2026-12-24. Source types: **[P]** primary policy, law or government text; **[V]** vendor documentation or store listing; **[T]** third party. Pages were mostly read through a summarising fetch tool, so check the exact wording before quoting. This is not legal advice.

Assumption throughout: chips can never be bought, cashed out, gifted or transferred.

> **Update, same day:** section 10 replaces the chip numbers in section 1 with the owner's numbers and **corrects the India risk in section 3**. In December 2026 the Indian regulator ordered the blocking of a social card game over its virtual chips.

## 1. Recommendation (one page)

**Chips**

| Item | Value |
|:--|:--|
| Starting balance | Guest 5,000. Linking Google adds 5,000 once per Google account, so signed-in = 10,000 |
| Daily bonus, signed in | Streak days 1-7: 500, 600, 700, 800, 900, 1,000, 1,500 (6,000 a week), then repeats. A missed day restarts at day 1 |
| Daily bonus, guest | Flat 500 |
| Bonus taper | Full below 50,000. Half from 50,000. None from 100,000 |
| Refill when broke | Balance under 100: set to 1,000. 4-hour cooldown, at most 3 a day |
| Entry (minimum balance) at launch | 100 (100), 500 (2,500), 1,000 (5,000). Also **Free**: entry 0, no chips move |
| Later, only if balances inflate | 2,500 (12,500) and 5,000 (25,000) with a 5% table fee, shown before joining |
| Rake at launch | None. The pot is exactly the entries |
| 4 players, entry E | Pot 4E, each winning partner receives 2E (net +E) |
| 2 players, entry E | Pot 2E, winner receives 2E (net +E) |
| Draw | Every entry is refunded |
| Bots | The house pays a bot's entry. A bot's winning share is removed, not given to its human partner |
| Bot rooms | At most the 500 table. Free table only if a seated human has 100,000 or more |
| Concede | The conceding side loses, as in the existing rules |
| Leave for good | The leaver loses the entry and gets no payout. A bot finishes. If that side wins, the partner gets only their own half and the leaver's half is removed |
| Disconnect | A bot plays until the player returns. The normal result counts if they return before the end, otherwise treat as leaving |
| Server fault or abandoned by all | Refund every entry |

One entry covers one **match** (a Normal deal or a whole Baazi), not one deal.

**Backend:** own ASP.NET Core server on **.NET 10**, with SignalR over WebSocket and PostgreSQL, reusing the C# core. .NET 8 support ended on 2026-11-10 [V1].

**Login:** the server creates a guest account silently. "Sign in with Google" through Credential Manager upgrades the same account. Skip Play Games Services at first.

**Rooms:** 6-character code from 28 symbols, shared by the Android share sheet with an App Link.

**The owner must decide before release**
1. Target audience. Chip stakes look like simulated gambling, which the Play Families policy lists as a violation [P2]. Recommended: 18+ only, in all countries.
2. Accept a higher content rating than an offline card game. Octro's Seep shows "Simulated Gambling" on Play today [V5].
3. A lawyer's view on Indian law (section 3).
4. A domain, a server budget, a Google Cloud project, a privacy policy, and a public account-deletion page.
5. Confirm chips stay unpurchasable, **including no chips for watching ads**.

## 2. Chip economy

### What comparable games publish

| Game | Published facts | Source |
|:--|:--|:--|
| Seep by Octro | Minimum boot 100 chips per team. The loser also pays per point of difference. States that chips have no real-money value | [V6] |
| Teen Patti by Octro | Up to 300,000 chips on joining, daily wheel, private tables, chips are sold, 18+ on iOS | [V7] |
| Teen Patti Gold | Private tables, boot selection, 4x boot tables, chips are sold, 18+. No starting amount published | [V8] |
| Zynga Poker | Current listing: 200,000,000 welcome chips. Older listings said 2,000,000, a clear sign of inflation | [V9] |
| Zynga Poker rake | "Small percentage" on cash games and tournaments. Its example pays 17k from a 20k pot | [V10] |
| Callbreak Game | 50,000 welcome coins, daily bonus and wheel, timed bonus, weekly quests, 18+ on iOS | [V11] |
| Ludo King | Daily reward that grows with consecutive days, wheel every 4 hours. No amounts found | [T1] |
| Seep (Sweep), another developer | Friends join by room code, 2 or 4 players, ban policy for quitting. No chips mentioned, 4+ on iOS | [V12] |

**Not found:** official starting balances for Teen Patti Gold and Ludo King, full entry tiers, exact streak tables, level thresholds, and published bot or disconnect rules. Rummy and Bhabhi chip figures were not found. The numbers in section 1 are therefore **design choices tested by simulation**, not copied from a market standard.

**Why small numbers.** Large balances exist to sell chip packs. With nothing to sell, 5,000 is easier to read and leaves room to grow.

**Levels.** Give XP for finished matches (for example 10, and 20 for a win), independent of the stake. Levels unlock card backs and titles, never chips. This keeps growth without inflation.

### Check: a 50% player

Assumptions: independent 50% results, no draws, signed-in streak never missed, start 10,000, 10 matches a day, launch tiers. "Careful" keeps 20 entries in reserve; "bold" always plays the highest table allowed. 4,000 runs.

| Player | Day 7, 10th / median / 90th percentile | Day 30 | Ever broke in 90 days |
|:--|:--|:--|--:|
| Careful | 11,000 / 15,800 / 20,400 | 18,600 / 33,600 / 51,600 | 0% |
| Bold | 4,500 / 16,000 / 26,000 | 12,600 / 35,100 / 54,850 | 0% |
| Bold, 30 matches a day | 1,900 / 14,000 / 34,000 | 2,100 / 32,600 / 66,650 | 0.2% |

Starting at 5,000 with the same bonus, "broke" stayed at or below 0.05%. The guest's flat 500 bonus was not simulated separately.

Mean balance in a closed group of 400 daily players, humans only, 10 matches a day:

| Setup | 30 days | 1 year | 2 years |
|:--|--:|--:|--:|
| All five tiers, no taper, no fee | 35,100 | 322,500 | 635,100 |
| All five tiers, taper, no fee | 34,915 | 173,426 | 262,793 |
| **Launch: three tiers, taper, no fee** | 34,762 | 124,227 | 148,415 |
| All five tiers, taper, 5% fee from the 2,500 table | 34,490 | 58,442 | 58,265 |

Reading:
- Arithmetic: average bonus 6,000 / 7 = 857 a day. The matches add nothing on average, so 30 days gives 10,000 + 25,700 = 35,700, which agrees with the table.
- The taper slows growth but **does not stop it**. Only the fee version is flat. So launch without a rake, watch the mean balance, and add the high tables with a fee if it passes about 150,000.
- Bots are a second source of chips. A player who beats bots 60% of the time at the 500 table reaches about 687,000 in a year without limits. The 100,000 rule stops this at about 100,000.
- Limits of the check: real players skip days, differ in skill, and quit. Tune with real data and keep all values in server configuration.

### Abuse

Two accounts can move chips by losing on purpose, which is a transfer in practice. The chips are worthless, so keep it simple: ledger every change, one welcome bonus per Google account, limit guest creation, and alert on repeated one-sided results. Every match needs an idempotent settlement ID so that a retry never pays twice.

## 3. Google Play and Indian law

### Google Play

| Question | Finding |
|:--|:--|
| Does the real-money gambling policy apply? | It targets wagering money, or items **bought with money**, for a prize of real-world value [P1]. Unpurchasable chips with no payout appear to fall outside it |
| Is simulated gambling banned on Play? | Not by the text found. The sentence "must not provide simulated gambling content" is in the list for apps that **show gambling ads** [P1]. Search summaries present it as a general ban, which is wrong. Do not show gambling ads |
| Children | The Families policy lists "Apps that include real or simulated gambling" as a violation [P2]. If any selected age group includes children, that policy applies |
| Child appeal | An app not aimed at children can still be rejected if its listing appeals to them, for example with young characters [P3] |

### Content rating

- Answer the IARC questionnaire again, truthfully, including the simulated gambling question. Changed content needs new answers.
- Google's rating page places simulated gambling at ESRB Teen, PEGI 12 and generic 12+ [P4]. Real results vary: Octro's Seep page mentions "Teen" and "Simulated Gambling" in the US [V5].
- Australia: simulated gambling is only permitted at R 18+, since 2024-09-22 [P5]. The definition covers interactive activity resembling an age-restricted betting service. Whether Seep with chips meets it is **not certain**.
- South Korea may need a separate GRAC rating [T2]. Leave Korea out at first.
- The final rating is known only after the questionnaire is submitted.

### India

| Point | Status |
|:--|:--|
| Act and Rules | The Promotion and Regulation of Online Gaming Act 2025 and the 2026 Rules are in force since 2026-05-01 [P6] |
| Online money game | Paying fees, depositing money **or other stakes**, expecting monetary or other enrichment. Banned for skill and chance alike [T3, copy of the Act] |
| Other stakes | Includes credits, coins and tokens, real or virtual, "purchased by paying money directly or by indirect means or as part of, or in relation to, an online game" [T3] |
| Online social game | No stakes for monetary gain, offered only for entertainment, recreation or skill. A subscription or one-time access fee is allowed [T3] |
| Registration | Only for e-sports and for categories the government notifies [P6]. I did not find a notified category for card games, but could not check the gazette |
| Provider duties | The government summary says every online game service provider needs a working grievance system. It also lists safety features suited to the risk, such as age checks and reporting [P6] |
| Penalty for money games | Up to three years in prison, a fine up to 1 crore rupees, or both [P6] |
| Court challenge | Pending at the Supreme Court. The case page, updated 2026-11-27, shows no final judgment [T4]. A hearing was reported for 2 December; its outcome was not found |
| Children's data | The data protection rules define a child as under 18 and need verifiable parental consent, with the main duties from May 2027 [T5] |

Free, unpurchasable chips appear to fit "online social game". This is a reading, not a ruling, and the Octro case in section 10.3 shows the regulator can take a stricter view. Selling chips, paid entry, prizes, sponsored rewards or cash-out would change it.

**The owner must confirm with an Indian lawyer:**
1. The game counts as an online social game, given the wide wording of "other stakes".
2. Whether chips earned by watching ads could count as bought "by indirect means".
3. Whether any notification or state gambling law requires registration or blocking, and whether a voluntary determination is worthwhile.
4. What the grievance contact, age gate and records must look like.
5. The rules of every other launch country.

Product wording: say "chips have no cash value and cannot be bought, sold or exchanged" on the chip screen and in the terms. Avoid casino images, "bet", "jackpot" and "real cash".

## 4. Backend

The server must own the deck, the legal-move check, bots, timers and chips. Each client receives only its own hand and public facts. The existing `BotView` is a good model for a `PlayerView`.

| Option | Hidden cards and reuse of C# | Small-scale cost | Guest to account, reconnect | Effort |
|:--|:--|:--|:--|:--|
| **Own ASP.NET Core + SignalR** | Full control. Uses the core as it is | One small server. Hetzner lists 1 GB from EUR 7.99 a month in Singapore, before VAT [V13]. Database backup and domain extra | Must be built. SignalR stateful reconnect covers short drops [V2] | Medium, plus operations |
| Unity Gaming Services | Good. C# modules up to .NET 9; stateful modules with turn timers for Unity 6.7+ [V14] | 1M calls, 20 compute hours, 1 GiB egress free a month. Lobby free. Relay 50 average CCU free [V15] | Anonymous sign-in, then link a provider [V16] | Medium. Vendor lock-in, 15-second call limit [V17] |
| Photon | Shared or player-hosted modes put authority on a player's device (my knowledge, page not reachable). Custom server plugins need Enterprise or self-hosting [V18] | Free 100 CCU, one app, Fusion or Quantum only. Then USD 8 a month for 200 CCU [V19] | Accounts and wallet need another service | Medium to high |
| Firebase | Possible with Cloud Functions, but the C# core would need a separate C# service | Functions need the Blaze plan; 2M calls a month free. Realtime Database: 100 connections free [V20] | Good anonymous-to-Google linking [V21] | High for rules and timers |
| Nakama | Strong authoritative matches. Handlers are Go, TypeScript or Lua, **not C#** [V22] | Apache 2.0, self-hosted, needs a Postgres-compatible database [V23]. Managed price not shown | Device login and account linking built in [V24]; reserved seats [V22] | High: rewrite and retest the rules |

**Why the own server wins:** the hard part, the rules and fair bots, already exists and is tested in C#. A second copy in another language is the largest risk. A turn-based game sends very little data. The price is that the owner must run, patch, back up and monitor a server.

**Second choice:** Unity Gaming Services, if nobody will operate a server. Its stateful modules look suited to card games, but I could not confirm their price, limits or release status.

Design notes:
- One process and one in-memory actor per room. Save options, decks and commands to PostgreSQL after every command, and replay them after a restart, as the offline save already does.
- Wallet: append-only ledger. Take entries and create the match in one transaction; settle in one transaction with a unique match ID.
- Commands carry a match ID and an expected sequence number. After a reconnect, send a fresh `PlayerView` snapshot rather than trusting missed events.
- Never send the deck, its seed or other hands. Never write hidden cards to client logs.
- **Main technical risk:** the SignalR .NET client has a history of failures in Android IL2CPP builds because of code stripping, worked around with `link.xml` [T6]. Prove it on a phone in the first two days. Fallback: `ClientWebSocket` with small JSON messages against a plain WebSocket endpoint.
- The offline build removes the internet permission (`OfflineManifest`). That step must change. Offline play must still work without a network or login.

## 5. Login, deletion and Data Safety

| Topic | Finding and choice |
|:--|:--|
| Guest | Create a random ID and secret, stored privately on the phone. Never use a hardware ID; Nakama's documentation gives the same advice [V24]. An unlinked guest is lost on uninstall, so say so |
| Google | Credential Manager with the web client ID and a server nonce. Offer both the bottom sheet and a button [V3] |
| Server check | Verify signature, `aud`, `iss`, `exp` and the nonce. Key the account on `sub`, never on email [V4] |
| Upgrade | Link Google to the current guest: same account, chips and history. If that Google account already has a player, ask which to open and **do not add balances together** |
| Play Games Services | Google says it is a platform identity and not the main system for saving game progress [V25]. Useful later for achievements |
| Unity bridge | Needs a small Android plugin or a maintained package. No package was evaluated |

**Account deletion [P7].** An app that lets users create accounts must offer deletion inside the app **and** through a web link. Data kept for security or legal reasons must be disclosed. The page does not mention guests. A server-side guest profile may count as an account, so offer deletion to guests too.

**Data Safety [P8].** Offline, the answer could be "no data collected". Online it changes. Likely entries:

| Data | Purpose |
|:--|:--|
| User ID, and name or email if stored | Account management |
| Game actions and chip history | App function, fraud prevention |
| IP address and other SDK data | Depends on use and logging; check each SDK |
| Crash logs, if added | Diagnostics |

Also declare encryption in transit and the deletion method. Recommended: do not store the email. Store `sub`, a chosen display name and a stock avatar. Use no chat at launch, only fixed phrases, which avoids moderation of free text.

## 6. Rooms and lobby

### Codes

| Item | Choice |
|:--|:--|
| Alphabet | `23456789BCDFGHJKMNPQRSTVWXYZ`, 28 symbols. No 0, O, 1, I, L, and no vowels, so few accidental words |
| Length | 6, shown as `K7M-4QX`. 28^6 = 481,890,304 codes |
| Creation | Secure random generator, unique among open rooms, blocklist for offensive strings |
| Input | Ignore case, spaces and the hyphen. Paste works |
| Expiry | 15 minutes without anyone in the lobby, 2 hours at most before the start, and at once when the match ends or the host closes it. "Play again" keeps the room |
| Limits | 10 joins a minute per account and 30 per IP address, then a growing delay. 5 rooms an hour per account. One open room per host |
| Error text | The same message for a wrong and an expired code |

With 1,000 open rooms and 10 guesses a minute, one attacker needs about 33 days on average to find a room. The code is an invitation, not a password; the host sees who joins and can remove them before the start. ASP.NET Core has built-in limiters by user or IP, with counters per server instance [V26].

I found no official text on how Jackbox or Among Us build codes. One low-quality article suggests 8 symbols from 32 [T7]. Six is my choice, because it is easier to read aloud and joins are limited.

### Sharing

- Use the Android share sheet (`ACTION_SEND`, `text/plain`) [V27]. Text: "Join my Seep table. Code K7M-4QX" plus `https://<domain>/r/K7M4QX`.
- An App Link needs `autoVerify` and `assetlinks.json` with the signing certificate [V28]. With Play App Signing, use the certificate from Play Console.
- Without the app, the link opens the website: show the code and a Play Store button. The code does not survive installation by itself, so keep it visible to copy.

### Lobby

1. **Create:** players (2 or 4), match type, houses, table, turn time. The entry and the exact win are shown before confirming.
2. **Seats:** drawn around the table, with partners opposite and in the same colour. Tap a free seat to move. Large code, Copy and Share.
3. **Bots:** an empty seat shows "Invite" and "Add bot". Bots always carry a "Bot" label. A human who joins replaces a bot before the start.
4. **Ready:** every human taps Ready. A change of table, rules or seats clears it. Host starts when all are ready. The balance is checked again and entries are taken at that moment, not on joining.
5. **Host leaves:** the longest-waiting human becomes host.

### Play, timers and disconnects

| Event | Behaviour |
|:--|:--|
| Turn time | 30 seconds, options 20 and 60. The bid also has 30. Warn at 10 with a sound and vibration |
| Time runs out | The bot logic plays that one turn |
| Two timeouts in a row | The seat becomes "Bot is playing" until the player taps "I'm back" |
| Connection lost | "Reconnecting" is shown to all. The turn clock continues, with one extra 30 seconds per match |
| Return | Allowed until the match ends. Control comes back at the next turn |
| Leave button | Says plainly that the entry is lost |
| All humans gone for 5 minutes | Match closed, entries refunded, noted for abuse checks |

The takeover bot sees only that seat's `PlayerView`, like every other bot. Supporting examples: Canasta Junction lets a host seat a robot and the player later retrieves the seat; Bridge Base Online removes the substitute when the player returns [T8]. SignalR treats a client as gone after 30 seconds of silence by default [V2], so turn timers must not depend on that signal. The timer values are my choices to test with players.

## 7. Suggested order

1. Prove SignalR in an IL2CPP Android build, and `PlayerView` filtering with a hidden-card test like the bots' test.
2. Server with guest accounts, rooms, bots, reconnect and Free tables.
3. Wallet ledger, entries, payouts, daily bonus and refill.
4. Google link, deletion in the app and on the web, Data Safety, content rating.
5. Closed test, then tune the numbers.

## 8. Not verified

- The gazette text of the Rules. India Code and one government page could not be read; the Act definitions come from a third-party copy.
- The Supreme Court position after 2026-11-27.
- The IARC result for this game, and the Australian and Korean outcomes.
- Entry tiers, starting chips and disconnect rules inside competitor apps. None was installed.
- The current state of SignalR under IL2CPP in Unity 6.7. Reports found were older.
- Photon authority details and Enterprise price, Nakama managed price, and Unity's price for stateful modules.
- Server load. No load test was done; one small server is an estimate.

## 9. Sources

**Primary [P]**
- P1 Play gambling policy: https://support.google.com/googleplay/android-developer/answer/9877032?hl=en
- P2 Play Families policy: https://support.google.com/googleplay/android-developer/answer/9893335?hl=en
- P3 Play target audience: https://support.google.com/googleplay/android-developer/answer/9867159?hl=en
- P4 Play content ratings: https://support.google.com/googleplay/answer/6209544?hl=en
- P5 Australian games classification guidelines: https://www.legislation.gov.au/F2023L01424/asmade/2023-10-27/text/original/epub/OEBPS/document_1/document_1.html
- P6 Government of India backgrounder on the 2026 Rules, 2026-04-30 (a summary, not the Rules): https://static.pib.gov.in/WriteReadData/specificdocs/documents/2026/apr/doc2026430859401.pdf
- P7 Play account deletion: https://support.google.com/googleplay/android-developer/answer/13327111?hl=en
- P8 Play Data Safety: https://support.google.com/googleplay/android-developer/answer/10787469?hl=en

**Vendor [V]**
- V1 .NET support: https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core
- V2 SignalR configuration: https://learn.microsoft.com/en-us/aspnet/core/signalr/configuration?view=aspnetcore-10.0
- V3 Credential Manager with Google: https://developer.android.com/identity/sign-in/credential-manager-siwg-implementation
- V4 Verify a Google ID token: https://developers.google.com/identity/gsi/web/guides/verify-google-id-token
- V5 Seep by Octro, Play listing: https://play.google.com/store/apps/details?id=com.octro.sweep
- V6 Seep by Octro, rules: https://seep.octro.com/
- V7 Teen Patti by Octro: https://apps.apple.com/us/app/teen-patti-octro-3-patti-rummy/id653418482
- V8 Teen Patti Gold: https://apps.apple.com/us/app/teen-patti-gold-poker-rummy/id889200846
- V9 Zynga Poker: https://apps.apple.com/app/id354902315 (older figure from a search excerpt of regional listings)
- V10 Zynga support on rake: https://zyngasupport.helpshift.com/hc/en/27-zynga-poker/faq/2120-my-chip-balance-is-missing-what-do-i-do-now
- V11 Callbreak Game: https://apps.apple.com/ly/app/callbreak-game/id1581385865
- V12 Seep (Sweep): https://apps.apple.com/us/app/id1502353945
- V13 Hetzner Cloud: https://www.hetzner.com/cloud/regular-performance
- V14 Unity Cloud Code modules: https://docs.unity.com/ugs/en-us/manual/cloud-code/manual/modules and https://docs.unity.com/en-us/cloud-code/3.2/modules/stateful-cloud-code
- V15 Unity pricing: https://unity.com/products/gaming-services/pricing
- V16 Unity anonymous sign-in: https://docs.unity.com/ugs/en-us/manual/authentication/manual/use-anon-sign-in
- V17 Cloud Code limits: https://docs.unity.com/en-us/cloud-code/latest/modules/reference/limits
- V18 Photon plugins: https://doc.photonengine.com/server/current/plugins/plugins-faq
- V19 Photon pricing: https://ai.photonengine.com/pricing.md
- V20 Firebase pricing: https://firebase.google.com/pricing
- V21 Firebase account linking: https://firebase.google.com/docs/auth/unity/account-linking
- V22 Nakama authoritative matches: https://heroiclabs.com/docs/nakama/concepts/multiplayer/authoritative/
- V23 Nakama README: https://raw.githubusercontent.com/heroiclabs/nakama/master/README.md
- V24 Nakama authentication: https://heroiclabs.com/docs/nakama/concepts/authentication/
- V25 Play Games Services: https://developer.android.com/games/pgs/overview
- V26 ASP.NET Core rate limiting: https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0
- V27 Android sharing: https://developer.android.com/training/sharing/send
- V28 Android App Links: https://developer.android.com/training/app-links/about

**Third party [T]**
- T1 Ludo King coins guide: https://www.cashify.in/how-to-get-coins-in-ludo-king-guide
- T2 Korea, search excerpts only: https://chambers.com/practice-guides/guides/gaming-law-2025/south-korea/law-and-practice and https://www.baijing.cn/article/49633
- T3 Copy of the 2025 Act: https://taxguru.in/corporate-law/promotion-regulation-online-gaming-act-2025.html
- T4 Supreme Court Observer: https://www.scobserver.in/cases/challenge-to-the-promotion-and-regulation-of-online-gaming-act-2025/ (2 December date from a search excerpt)
- T5 Data protection rules, search excerpts only: https://www.scconline.com/blog/post/2025/12/26/digital-personal-data-protection-rules-2025-key-highlights/ and https://www.livelaw.in/amp/top-stories/digital-personal-data-protection-rules-2025-notified-309928
- T6 SignalR and IL2CPP, search excerpts only: https://issuetracker.unity3d.com/issues/signalr-hubconnectionbuilder-fails-when-run-in-non-windows-il2cpp-builds and https://github.com/dotnet/aspnetcore/issues/12102
- T7 Room code length, search excerpt only: https://www.positioniseverything.net/how-short-should-a-multiplayer-room-code-be/
- T8 Seat takeover, search excerpts only: https://help.canastajunction.com/hc/en-us/articles/35512932640407-How-to-manage-disconnected-players and https://www.bridgebase.com/forums/topic/86146-replacement-by-robot/

## 10. Follow-up

Same rules as above: seen on 2026-12-24, sources marked [P], [V] or [T], listed in 10.8.

### 10.1 Decision table

| Topic | Owner's number | Verdict |
|:--|:--|:--|
| Start | 10,000 for everyone, guests too | **Keep.** 20 games at 500. Drop the 5,000 link bonus from section 1 |
| Entry | 500 | **Keep.** Later 1,000, with a minimum balance of 5,000 |
| Prize | By rank | **Change.** Seep has two sides, not ranks. 2 players: winner 1,000. 4 players: 1,000 to each winning partner. No 3-player mode exists |
| "Every game has a winner" | | **Exception.** A Normal match can be a draw under the existing rules: refund 500 each |
| Streak | 500, 600, 700, 800, 900, 1,000, then 1,200 | **Keep, with the taper:** half from 50,000 coins, none from 100,000 |
| Missed day | Back to day 1 | **Keep.** Show it before the player loses it |
| Day boundary | IST | **Keep.** Server time, UTC+5:30, no daylight saving. One claim per account and IST date, enforced by a unique key |
| Out of coins | | Below 500: set to 1,000. 4-hour cooldown, 3 a day |
| Table fee | | None at launch |
| Coin packs, Rs 9 for 100,000 | Later | **Do not plan on this for India.** See 10.3 |

Bot rooms: the house pays the bots and removes their winnings, only at the 500 table. A room with bots is free-play once a seated human has 100,000.

### 10.2 What comparable games do

| Question | Finding | Source |
|:--|:--|:--|
| Start versus entry | 8 Ball Pool: London costs 25 and a fan guide recalls 250 starting coins, about 10 games. **Unverified** | [T9] |
| Table prize, 2 players | 8 Ball Pool, fan guide: 25 pays 50, 100 pays 200, 500 pays 1,000, 2,500 pays 5,000. So no visible fee | [T9] |
| Prize, 4 players | Ludo King: the top three of four receive coins. No amounts found | [T1] |
| Prize, 3 players | Nothing found | |
| Rake | Zynga Poker takes a "small percentage"; its example pays 17k of 20k | [V10] |
| Streak broken | "Back to square one" is common. More forgiving models are also used, and some games sell a repair. Opinion, not measured data | [T10] |
| Out of coins | 8 Ball Pool gives small timed amounts; Ludo King has a wheel every 4 hours | [T11], [T1] |

**Not found:** Carrom Pool's starting coins and entry fees, Ludo King's entry fees, and Teen Patti Gold's starting chips.

**Prices in India (App Store listings)**

| Game | Pack | Price | Coins per rupee |
|:--|:--|--:|--:|
| Ludo King [V29] | 10,000 | Rs 89 | 112 |
| Ludo King | 50,000 | Rs 179 | 279 |
| Ludo King | 100,000 | Rs 269 | 372 |
| Teen Patti Gold [V30] | 10 million | Rs 199 | 50,251 |
| Teen Patti Gold | 75 million | Rs 999 | 75,075 |
| 8 Ball Pool [V31] | "Stack of Coins", "Pile of Coins" | Rs 179, Rs 449 | Amount not shown |
| Carrom Pool [V32] | "Bunch of Coins" | Rs 179 | Amount not shown |
| **Owner's idea** | 100,000 | Rs 9 | 11,111 |

Coins of different games are not comparable, so compare with the entry fee: Rs 9 would buy 200 games, or 83 days of the top daily reward. That would make the daily reward pointless. Rs 9 itself is a real price point (Ludo King sells 10 spins for it).

### 10.3 Selling coins that are then staked

**Plain answer: high risk in India. Do not sell coins there, and do not build the shop now.**

| Fact | Source |
|:--|:--|
| "Other stakes" names coins and tokens, real or virtual, bought with money directly or indirectly, or in relation to an online game | [T3] |
| An online money game means paying money or other stakes in expectation of "monetary **and other enrichment**" | [T3] |
| The regulator classified **Teen Patti - Octro** as an online money game and directed that it be blocked, although its chips cannot be cashed out | [T12] |
| Octro went to the Delhi High Court in December 2026. The court asked whether bought chips can be "enrichment", saw a mixed free and paid model, and noted that Rule 8(2) seems to allow some chip purchases. **No ruling and no interim relief reported.** Next hearing 2027-01-28 | [T12], [T13] |
| A law firm says tokens that cannot be redeemed may still be "other stakes" if they can be used to play other games or buy items otherwise sold for money. Skins and similar items are more likely to be fine | [T14] |
| The regulator told app stores in July 2026 to stop enabling money games and to make them inaccessible | [T15] |
| Penalty: up to 3 years in prison, a fine up to 1 crore rupees, or both | [P6] |

Buying coins for rupees and staking them to win more coins is the same pattern as the Octro case. Seep is also a traditional card game with staked chips. **Even free chips are not risk-free** until that case is decided; they are clearly safer because nothing is paid.

**Google Play**

| Rule | Effect |
|:--|:--|
| Real-money policy [P1] | Wagering items bought with money is forbidden when the prize has real-world value. Coins without any cash value appear to stay outside. Cash-out, gift cards or trading would break it |
| Payments policy [P9] | Bought coins must use Play Billing unless an exception applies, and may only be used in the same app |
| Rating and Families [P2, P4] | Simulated gambling, so an adult audience. Selling coins makes this harder to dispute |
| Local law | Play can also remove an app in one country after a government order |

**What to do**
1. Keep coins free, not transferable, and never exchangeable. Offer only cosmetics or ad removal if money is needed.
2. Keep the ledger's type field extensible. That is enough preparation. Do not ship a disabled shop, price or "coming soon" text.
3. If coins are ever sold: only outside India, after legal advice, and in a separate bucket (`purchased` and `earned`) so they can be refunded and reported.
4. Get an Indian lawyer's opinion on **free** staked coins before release. Until then keep a server switch that turns every table into a free table.

### 10.4 Simulation with the owner's numbers

Assumptions: 50% results, no draws, 10 matches a day, streak never missed, refill as in 10.1, 4,000 runs. "Taper" is half from 50,000, none from 100,000. At the 1,000 table the player drops to 500 when the balance is too low.

| Setup | Day 7, 10th / median / 90th | Day 30 median | 1 year median | Under 500 at least once in 90 days |
|:--|:--|--:|--:|--:|
| 500, no taper | 10,700 / 15,700 / 21,700 | 43,300 | 444,300 | 0.1% |
| **500, taper** | 10,700 / 15,700 / 21,700 | 43,300 | 113,900 | 0.1% |
| 1,000 whenever affordable, no taper | 5,700 / 15,700 / 25,700 | 43,300 | 445,300 | 14.4% |
| 1,000 whenever affordable, taper | 5,700 / 15,700 / 25,700 | 43,300 | 124,100 | 14.4% |
| **1,000 only from 5,000, taper** | 4,200 / 15,700 / 27,700 | 43,300 | 124,400 | 3.4% |
| 500, taper, 30 matches a day | 6,700 / 15,700 / 25,700 | 43,200 | 123,200 | 7.7% |
| 500, taper, plays 60% of days | 8,300 / 12,500 / 17,100 | 21,500 | 98,250 | 0.8% |

Mean balance of 400 daily players, humans only, 500 table:

| Setup | 30 days | 1 year | 2 years |
|:--|--:|--:|--:|
| No taper | 43,300 | 445,300 | 883,300 |
| **Taper** | 42,948 | 118,398 | 129,498 |
| Taper and 5% fee | 35,731 | 101,096 | 101,250 |

**Verdict:** the owner's numbers work. Nobody runs dry quickly, and the refill is rarely needed. Without the taper, coins grow by about 1,200 a day per player for ever, so 500 soon means nothing. With it, growth almost stops. The fee adds little; leave it out.

A player winning 60% against bots passes 800,000 in a year without limits, and stays near 100,000 with the bot-room rule.

### 10.5 Facebook Login

Current Graph API: **v27.0**, introduced 2026-11-04 [V33]. Keep the version in configuration.

**Flow through the server and the system browser**

| Step | Call |
|:--|:--|
| 1. App opens a Custom Tab or the browser | `https://<server>/auth/facebook/start`, with a one-time login ID and a challenge made from a secret kept in the app |
| 2. Server redirects | `https://www.facebook.com/v27.0/dialog/oauth?client_id=...&redirect_uri=...&state=...&response_type=code&scope=public_profile` [V34] |
| 3. Facebook returns | `https://<server>/auth/facebook/callback?code=...&state=...` |
| 4. Server exchanges the code | `GET https://graph.facebook.com/v27.0/oauth/access_token` with `client_id`, `redirect_uri`, `client_secret`, `code` [V34] |
| 5. Server reads the player | `GET https://graph.facebook.com/v27.0/me?fields=id,name` with the token and `appsecret_proof` |
| 6. Optional check | `GET https://graph.facebook.com/debug_token`: `app_id`, `user_id`, `is_valid` [V34] |
| 7. Back to the app | App Link with a one-time code. The app sends it with its secret and receives our own session |

Rules:
- `state` is random, single use and short-lived. The redirect address must match exactly; strict mode is required [V35].
- The app secret stays on the server. **Throw the Facebook token away after step 5.** Apple forbids storing social tokens off the device (10.7), and nothing here needs it.
- Never use an embedded WebView: Facebook stopped supporting it on Android in 2021 [V36].
- **Is this allowed?** Facebook documents this manual flow for apps without its SDK, and names Custom Tabs as the replacement for WebViews. I found no sentence that explicitly approves a server-side flow for a Unity Android app, and none that forbids it. The official SDK is the documented Android route and the fallback.
- `public_profile` is enough for `id` and `name` [V37]. Do not ask for `email` or friends.
- `id` is **app-scoped**: unique to this app [V37]. Key the account on it, never on the name.

**Review and live mode.** The documentation disagrees with itself:

| Page | Says |
|:--|:--|
| Login overview [V38] | `public_profile` and `email` can be requested from anyone without review |
| Access levels [V39] | New consumer apps are approved for advanced access to both, but it must be switched on. Advanced access in general needs business verification |
| Release [V40] | An app used by people without a role on it must go through review |

Plan for no review of `public_profile`, but look at the dashboard on day one, because business verification needs documents and time. The app must be live before the public can log in. Icon and category are listed as required for live mode [V41]; have the privacy policy and deletion address ready too.

**Data deletion [V42].** Give Facebook either a deletion callback or a page with instructions. Build the callback:
1. Facebook sends a POST with `signed_request` = `signature.payload`, both base64url.
2. Compute HMAC-SHA256 over the **encoded payload text** with the app secret, compare in constant time, reject on mismatch.
3. Decode the payload and read `user_id`, the app-scoped ID.
4. Start the deletion and answer with JSON: `url` (status page) and `confirmation_code`.

Meta's policies restrict online gambling apps [V43]. They do not mention simulated gambling, so the owner should describe the game honestly in the app form.

### 10.6 Google, one account and one session

**Google**

| Item | Value |
|:--|:--|
| Discovery | `https://accounts.google.com/.well-known/openid-configuration` (checked directly) |
| Authorisation | `https://accounts.google.com/o/oauth2/v2/auth` |
| Token | `POST https://oauth2.googleapis.com/token`, `grant_type=authorization_code` |
| Keys | `https://www.googleapis.com/oauth2/v3/certs` |
| Scope | `openid profile`. The page does not say clearly whether `openid` alone is accepted [V44] |

**Do not copy the Facebook flow for Google.** Google's policy says not to use a "web" client type for a native Android or iOS app, and forbids embedded browsers [P10]. Custom URI schemes are no longer supported on Android [V45]. Use **Credential Manager** on the phone and verify the ID token on the server (section 5). It takes the web client ID as its server client ID, which is the documented use.

**One account**
- Tables: `player`, and `identity(provider, subject)` with a unique key. Guest, Facebook, Google and later Apple all point to one player.
- Linking a new identity to a guest keeps the coins. If the identity already has a player, open that one and leave the guest's coins behind. Never add balances: every guest starts with 10,000, so adding them would be free coins without end.
- Do not merge accounts by name or email.
- Signup bonus: once per player, with a unique ledger key. Limit new guests per network address.

**One active session (design choice)**
- One session ID per player. A new login replaces it in a transaction; the old connection gets "You are signed in on another phone" and closes.
- Every command carries the session, so an old phone cannot play or claim.
- If a match is running, the new phone takes over the seat. No second entry is charged.
- A short network drop resumes the same session and is not a new login.

### 10.7 App Store

| Topic | Finding |
|:--|:--|
| Sign in with Apple | Guideline 4.8: with Facebook or Google for the main account, the app must also offer a login that limits data to name and email, lets users hide the email, and does not track for ads without consent [P11]. Sign in with Apple is the usual answer. Guest play alone does not clearly satisfy this |
| Login not forced | Guideline 5.1.1(v): core play that is unrelated to a social network must work without it or by another way [P11]. Guest play covers this |
| Social tokens | The same rule forbids storing social network tokens off the device, and asks for a way to disconnect inside the app [P11] |
| Account deletion | Required in the app. Apple says people should also be able to delete **guest accounts**. Revoke Sign in with Apple tokens [P12] |
| Age rating | Apple defines simulated gambling as betting or wagering **without** real money. Frequent: 18+. Infrequent: 13+, but R 18+ in Australia [P13]. An entry stake in every match points to **18+** |
| Gambling rules | Guideline 5.3 covers real-money gaming and bans buying currency for it [P11] |
| Bought coins | May not expire [P11] |

**Needed for an iOS build**
- A Mac with Xcode 26 or later. Apple has required it for uploads since 2026-04-28 [P14]. Unity 6.7 also needs Xcode 26 and iOS 16+ [V46].
- Unity makes an Xcode project on any computer, but compiling it needs macOS. Unity's cloud build is an alternative [V47].
- Apple Developer Program, USD 99 a year. In India enrolment works only through the Apple Developer app, with two-factor login [V48].
- An iPhone for tests, an iOS counterpart for each Android plugin (login, share, haptics), Universal Links, and App Store privacy answers.

### 10.8 Owner's setup list

1. Domain with HTTPS, and public pages for privacy policy, terms and account deletion.
2. Meta developer account and app with the Facebook Login use case: icon, category, privacy address, exact redirect address, strict mode on, embedded browser login off, deletion callback. Switch `public_profile` to advanced access, then go live. Give the app ID and secret to the server's secret store, never to the repository.
3. Google Cloud project: consent screen, one web client and one Android client with the package name and the signing certificate fingerprints, including the Play App Signing one.
4. Indian lawyer: free staked coins now, coin sales never without a written opinion.
5. Play Console: 18+ audience, new content rating, Data Safety, deletion address.
6. For iOS: Mac, Apple membership, Sign in with Apple.

**Not verified in this follow-up**
- The Octro order itself. Only press reports were read, and one gives a weekday that does not match its date.
- The text of Rules 8 and 9.
- Which Facebook access step a brand-new app really meets. No app was created and no login was tested.
- 8 Ball Pool figures (fan guides, search excerpts) and all missing amounts named in 10.2.
- Whether Play's lowest price in India is still Rs 10 (a 2015 figure); listings show items from Rs 4.
- How the IARC and Apple questionnaires will rate Seep.

**Added sources**
- P9 Play payments: https://support.google.com/googleplay/android-developer/answer/9858738?hl=en
- P10 Google OAuth policies: https://developers.google.com/identity/protocols/oauth2/policies
- P11 App Review Guidelines: https://developer.apple.com/app-store/review/guidelines/
- P12 Apple account deletion: https://developer.apple.com/support/offering-account-deletion-in-your-app/
- P13 Apple age ratings: https://developer.apple.com/help/app-store-connect/reference/app-information/age-ratings-values-and-definitions/
- P14 Apple upcoming requirements: https://developer.apple.com/news/upcoming-requirements/
- V29 Ludo King, India: https://apps.apple.com/in/app/ludo-king/id993090598
- V30 Teen Patti Gold, India: https://apps.apple.com/in/app/teen-patti-gold-poker-rummy/id889200846
- V31 8 Ball Pool, India: https://apps.apple.com/in/app/8-ball-pool/id543186831
- V32 Carrom Pool, India: https://apps.apple.com/in/app/carrom-pool-disc-game/id1420551478
- V33 Graph API versions: https://developers.facebook.com/docs/graph-api/changelog/
- V34 Facebook manual login flow: https://developers.facebook.com/docs/facebook-login/guides/advanced/manual-flow
- V35 Facebook Login security: https://developers.facebook.com/docs/facebook-login/security/
- V36 WebView support ended (search excerpt): https://developers.facebook.com/blog/post/2021/06/28/deprecating-support-fb-login-authentication-android-embedded-browsers/
- V37 User fields: https://developers.facebook.com/docs/graph-api/reference/user/
- V38 Login overview: https://developers.facebook.com/docs/facebook-login/overview
- V39 Access levels: https://developers.facebook.com/docs/graph-api/overview/access-levels
- V40 Release: https://developers.facebook.com/docs/development/release
- V41 Basic settings: https://developers.facebook.com/docs/development/create-an-app/app-dashboard/basic-settings
- V42 Data deletion callback: https://developers.facebook.com/docs/development/create-an-app/app-dashboard/data-deletion-callback
- V43 Meta developer policies: https://developers.facebook.com/devpolicy/
- V44 Google OpenID Connect: https://developers.google.com/identity/openid-connect/openid-connect
- V45 Google OAuth for native apps: https://developers.google.com/identity/protocols/oauth2/native-app
- V46 Unity 6.7 requirements: https://docs.unity.com/en-us/engine/6000.7/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements
- V47 Unity cloud build, Xcode versions (search excerpt): https://docs.unity.com/en-us/build-automation/reference/available-xcode-versions
- V48 Apple enrolment (search excerpt): https://developer.apple.com/support/enrollment/
- T9 8 Ball Pool guides (search excerpts): https://www.appgamer.com/8ballpool/strategy-guide/all-the-pools-tables and https://www.allclash.com/8-ball-pool-coin-farming-with-the-right-bankroll/
- T10 Streak design (search excerpt): https://medium.com/ironsource-levelup/keeping-players-engaged-common-strategies-for-daily-login-by-top-studios-b20d9b595035
- T11 8 Ball Pool (search excerpt): https://en.wikipedia.org/wiki/8_Ball_Pool
- T12 Octro case: https://lawbeat.in/news-updates/delhi-hc-octro-teen-patti-virtual-chips-online-money-game-ogai-report-1662377
- T13 Octro case (search excerpts): https://www.exchange4media.com/media-others-news/octro-tells-delhi-hc-ogais-interpretation-could-bring-most-social-gaming-apps-under-ban-161458.html
- T14 Nishith Desai Associates on the Act and Rules: https://www.nishithdesai.com/default.aspx?id=15586
- T15 Notice to app stores, 2026-08-04: https://theprint.in/india/governance/exclusive-1st-big-push-under-online-gaming-law-govt-tells-app-stores-otts-to-stop-enabling-money-games/3004996/
