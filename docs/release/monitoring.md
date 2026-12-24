# After the launch

This work starts with the first public version, so SEEP-27 stays open.

## Every day in the first two weeks, then weekly

- [ ] Play Console, Android vitals: crash rate under 1.09%, ANR rate under 0.47% (Google's limits for bad behaviour)
- [ ] New reviews, answered within two days
- [ ] `/health` answers. An outside uptime check should ask every few minutes
- [ ] Server log: no `ERROR` or `FATAL`. Look up a complaint by its correlation ID
- [ ] Reports from players (`reports` table)
- [ ] The newest file in `/data/backups` is from today, and one copy is stored elsewhere
- [ ] Coins: total balance per player grows slowly. If it jumps, look at `economy.json`

## Review replies

| Case | Reply |
|:--|:--|
| Praise | Thank you for playing Seep! Tell us which feature you would like next. |
| "Bots cheat" | Thank you for writing. Bots get only their own cards and what is on the table, the same as you. On Hard they remember every card played, which can feel like more. You can choose Easy or Medium in Play solo. |
| "Shuffle is unfair" | Thank you for writing. The deck is fixed before the first bid, and after each online deal the app checks that it was not changed. The result shows this check. |
| "Illegal move, no reason" | Sorry about that. Please update: the game now says why a card cannot be played. If something is still unclear, tell us the cards on the table. |
| Lost coins after a disconnect | Sorry about that. A bot plays for you while you are away, and you can return to the same game. Please send us the date and time so that we can look it up. |
| Rule differs at home | Seep is played differently in many families. You can choose 2 or 4 players, one deal or baazi, Multiple or Fix 2, and the under-9 rule. Which rule do you miss? |
| Crash | Sorry about that. Please send your phone model and what you did last to our support address. We will look into it at once. |
| Wants to buy coins | Coins are free and cannot be bought. You get a daily reward, and a refill when you run out. |

Never ask for passwords or login codes in a reply.
