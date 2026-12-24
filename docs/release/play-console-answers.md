# Answers for the Play Console

Prepared for the owner, who enters and confirms them. They describe version 1.0 with the online server.

## Data safety

| Question | Answer |
|:--|:--|
| Collects or shares user data | Collects: yes. Shares: no |
| Encrypted in transit | Yes (https / wss only in release builds) |
| Can users request deletion | Yes: in the app, and at `https://your-domain/delete` |
| Personal info: Name | Collected, optional, for app functionality (the player name) |
| Personal info: User IDs | Collected for app functionality and account management (account number; Facebook or Google number if the player logs in) |
| App activity: other user-generated content, in-app actions | Collected for app functionality (games, coins, reports, blocks) |
| Device or other IDs | Collected, optional, for app functionality: the notification address of the phone (Firebase), if the player allows notifications |
| Location, contacts, messages, photos, financial info | Not collected. Ready-made messages are passed on and not stored |
| Processed only on the phone | Everything in offline play |

## Content rating (IARC)

| Question | Answer |
|:--|:--|
| Category | Game |
| Violence, sexuality, language, drugs | No |
| Simulated gambling | **Answer yes if the question covers card games with virtual coin entry and prizes.** No real money, no purchases, no cash-out |
| Players can interact | Yes: ready-made messages and names. Blocking and reporting are in the app |
| Shares location | No |
| Digital purchases | No |

## Other declarations

| Item | Answer |
|:--|:--|
| Target audience | 18 and over |
| Ads | No |
| Financial features | None |
| Government, news, health | No |
| Real-money gambling | No |
| App access for review | All features work as a guest; no login is needed |
| Privacy policy | `https://your-domain/privacy` |
| Terms and conditions | `https://your-domain/terms` (also in the app: Settings, and before the first online game) |

**Before release:** India's online gaming law and the Play rules on simulated gambling change often. Ask an Indian lawyer to confirm that free coins without purchase or cash value are allowed for this app. See [research-online-chips.md](../research-online-chips.md).
