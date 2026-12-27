# Seep Game Rules (normative)

The code follows this file. Reasons and sources: [research.md](research.md). If a rule changes, change it here, in `Strings.cs` and in the tests in the same ticket.

## 1. Options

| Option | Values |
|:--|:--|
| Players | **4**: seats 0-3, sides 0+2 and 1+3, partners opposite. **2**: seats 0 and 1, no partner |
| Match | **Normal**: one deal, higher score wins, equal is a draw. **Baazi**: the difference is carried until one side leads by 100 |
| Houses | **Multiple House**: no limit. **Fix House 2**: at most two houses on the table |
| Under 9 | Baazi only, default on: a side scoring fewer than 9 in a deal loses the baazi at once. *Owner still to confirm* |

Any other player count is an error. Play is clockwise (owner's decision, SEEP-54): the next seat is always `seat + 1`, which sits to the left.

## 2. Cards

52 cards. Capture value: A=1, 2-10 face value, J=11, Q=12, K=13.

| Scoring cards | Points |
|:--|--:|
| Every spade, its own value (A♠=1 ... K♠=13) | 91 |
| A♥, A♦, A♣, 1 each | 3 |
| 10♦ | 6 |
| All others | 0 |
| **Total in every deal** | **100** |

## 3. States

| State | Accepts | Goes to |
|:--|:--|:--|
| `Bidding` | `Bid` from the bidder | `FirstTurn` |
| `FirstTurn` | `Play` from the bidder, using the bid | `Turn` |
| `Turn` | `Play` from the current seat | `Turn`, or after play 48 `DealScored` or `Over` |
| `DealScored` | `NextDeal` (Baazi only) | `Bidding` |
| `Over` | nothing | |

`Concede` is accepted in every state except `Over`. A rejected command changes nothing and returns a reason (section 9).

## 4. Deal and bid

1. The dealer gives 4 cards to the player on their left, the **bidder**, and puts 4 cards face down on the table.
2. If the bidder has no card worth 9 or more, the 4 cards are shown and the **same dealer** shuffles and deals again.
3. Otherwise the bidder must bid 9 to 13 and must hold a card of that value. Passing is not possible.
4. The 4 table cards are turned up and the bidder plays the **first turn, before the rest is dealt**.
5. The rest is dealt. The bidder then has 11 cards and everyone else 12.

**First turn:** build the bid house, capture with a card of the bid value, or throw a card of the bid value. Throwing is allowed only if that card captures nothing.

**Two players:** four hands of 12 are dealt and two stay face down. After both players have played 12 cards (play 24), the loose cards stay, each player takes a second hand, and play goes on in turn. There is no second bid.

A deal is always 48 plays.

## 5. A turn

Play exactly one card. It is used in a house (section 6), or it captures, or it is thrown.

**Capture is compulsory.** A card that is not used in a house picks up the house of its value and every separate group of loose cards that adds up to its value. When groups share a card the player chooses, but may not leave a further complete group behind. A house is picked up whole, only by a card of its value, and never as part of a sum.

**Throw.** Only when the card captures nothing. It stays on the table as a loose card.

| Example | Result |
|:--|:--|
| Play 8, table 5 3 6 2 8 | Takes everything: 8, 5+3, 6+2 |
| Play J, table 2 3 5 6 | Takes 5+6, or 2+3+6. Not both |
| Play J, table J-house, 2 4 6 9 | Takes the house and 2+9. 4 and 6 stay |
| Play Q, table 9-house and 3 | Captures nothing: a house is never part of a sum |

## 6. Houses (ghar)

A house has a value from 9 to 13, one or more sets that each add up to it, and one or two owners. One set is a **normal** house, two or more sets make it **pakka**.

| Move | What happens | Rules |
|:--|:--|:--|
| **Build** | Played card + loose cards make a new house. A card of the full value may be put on loose cards worth the same | Hold a card of the value after the play. Fix House 2: not if two houses are on the table |
| **Raise** | One hand card is added to a normal house, giving it a higher value up to 13 | Not your own house, never pakka, no table cards. Hold a card of the new value. You become the only owner |
| **Cement** | A second set, using the played card, is added to a normal house | See ownership |
| **Add** | A further set, using the played card, is added to a pakka house | See ownership |

**Same value joins.** There is never a second house, or a loose card, of the same value as a house. When a house is built, raised, cemented or added to, every loose group worth its value joins it. When groups share a card the player chooses. A house raised to the value of another house joins that house and becomes pakka.

**Ownership**
- The builder or raiser owns the house.
- Cementing or adding to a house that only opponents own makes you a second owner. You must hold a card of its value after the play.
- Cementing or adding to a house your partner owns needs no card and does not make you an owner. This includes raising another house into it.
- Every owner keeps a card of the value until the house is picked up or raised, so cementing your own house with a matching card needs two of them.
- No rule lets you rely on your partner's card for a new house.

**Loose groups when throwing.** A thrown card may leave loose cards that add up to the value of a house. They stay loose.

**No dead ends.** Capturing or throwing is always possible: the card kept for a house can always pick that house up. So no house is left when a hand runs out.

| Example | Result |
|:--|:--|
| Hold 7 and 9, table 2: play 7 | Builds a normal 9 house |
| Hold K K, table K: play K | Builds a pakka 13 house, one K kept |
| Hold 4 and K, table 9-house of an opponent: play 4 | Raises it to 13. You own it, the old owner is free |
| Hold 3 and Q, table 9-house, own Q-house: play 3 | 9 becomes 12 and joins: one pakka Q-house |
| Hold one K, own the 13 house: put K on it | Rejected (`KeepCard`). The K can only pick the house up |
| Fix House 2, houses 9 and 12, build 10 | Rejected (`HouseLimit`). Raising 9 to 10 is allowed |

## 7. Seep

A capture that leaves no loose card and no house is a seep. Play 1 scores 25, plays 2-47 score 50, play 48 scores 0. It can happen several times in a deal. The next player can only throw, or the deal goes on with an empty table.

After play 48 the cards left on the table go to the side that captured last. That is never a seep. If nobody captured in the whole deal, the leftovers go to the side that played last, so the total stays 100.

## 8. Scoring

Deal score = card points + seep bonuses. Card points of both sides always add up to 100.

**Normal:** higher deal score wins. Equal is a draw.

**Baazi,** checked only at the end of a deal, in this order:
1. *Under 9* on, and a side scored fewer than 9 (bonuses included): that side loses the baazi.
2. New lead = old lead + difference. A lead of 100 or more wins the baazi.
3. Otherwise the next deal starts.

| Worked baazi | Side A | Side B | Lead |
|:--|--:|--:|:--|
| Deal 1 | 70 | 30 | A by 40 |
| Deal 2 | 45 + 50 | 55 | A by 80 |
| Deal 3 | 60 | 40 | A by 100, A wins |

| Worked deal | Side A | Side B |
|:--|--:|--:|
| Spades | K Q J 10 9 5 = 60 | A 2 3 4 6 7 8 = 31 |
| Aces | A♥ A♦ = 2 | A♣ = 1 |
| 10♦ | 6 | 0 |
| **Total 100** | **68** | **32** |

**Next dealer.** If the dealer's side is behind or level, the same dealer deals again. If it is ahead, the deal passes to the left. After a baazi it goes to the partner of whoever would have dealt (two players: that player). The lead then starts again at 0. In Normal, "ahead" means the winner of the deal just played.

**Conceding** loses the match for the conceding side.

## 9. Reasons for a rejected move

| Code | Meaning |
|:--|:--|
| `WrongPhase`, `NotYourTurn`, `Busy` | Wrong state, wrong seat, or sent from inside an event |
| `CardNotInHand`, `CardNotOnTable`, `NoSuchHouse` | The move names something that is not there |
| `BidNotAllowed` | Not 9 to 13, or no card of that value |
| `MustUseBid` | First turn without the bid value |
| `MustPickUp` | Thrown although it captures something |
| `LeftBehind` | A complete group was left on the table |
| `WrongTotal` | The cards do not add up |
| `HouseValue` | House value outside 9 to 13 |
| `NeedCard` | No card of the house's value left in hand |
| `KeepCard` | The card is needed for a house you own |
| `OwnHouse`, `PakkaHouse` | Raising your own house, or a pakka one |
| `HouseLimit` | A third house in Fix House 2 |

## 10. Fair bots

- A bot gets a `BotView`: its own hand, the table, card counts, and the public history. The view holds no engine, no other hand, no face-down or undealt card.
- It may use what the game shows: the owner of a 13 house holds a King; three Kings seen means one is still out, **but not who has it**.
- Levels differ only in how well they use this. Shuffles are never adjusted.
  - **Easy** thinks like Medium, but plays every third turn without thinking.
  - **Medium** weighs each move: points now, what the next player can take, and what the houses are worth to its team. It counts the cards that are gone.
  - **Hard** also imagines twelve ways the hidden cards may lie and plays the next twelve turns through for its best moves, partner included. Online bots always play on this level.
- A test changes the hidden cards and proves the bot's move stays the same.

## 11. Checked after every command

1. All 52 cards are in exactly one place: undealt, face-down hands, hands, table, captured piles.
2. Houses are worth 9 to 13, one per value, every set adds up, and no loose card has a house's value.
3. Every owner holds a card of their house's value.
4. Fix House 2 never has a third house.
5. At the end of a deal card points total 100, 48 cards were played and no house is left.
