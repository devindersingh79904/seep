# Regression checklist

Every bug a player finds gets a row here and is checked before each release. Rows are never removed. "Test" names the automated test in `Assets/Seep/PlayTests`; what is seen or felt is also checked on a phone or the emulator.

| Id | Bug | Check | Expected | Test |
|:--|:--|:--|:--|:--|
| R01 | A quick drag was lost | Flick a hand card to the table at once | The card follows from the first touch | `AFlickThatLeavesTheCardAtOnceStillDragsIt` |
| R02 | A card needed extra taps after a drag | Drop a card where it can mean two things | Two choices appear; the left or right side decides, no tap | `TheSideOfTheDropChooses` |
| R03 | Houses showed too many cards | Build a house of more than four cards | At most the last four are shown, all of them after a tap on the house | `TheSideOfTheDropChooses` |
| R04 | Table cards could not be put together | Drag one table card on another | They lie together, and a hand card picks up both | `CardsOnTheTableCanBePutTogether` |
| R05 | The partner did not sit opposite | Start a game for four | Partner on top, opponents left and right | `PlayersSitClockwiseFromEverySeat` |
| R06 | The hand stayed tiny after turning the phone back | During a game turn sideways and back | Two rows, same card size as before | `TurningThePhoneAndBackKeepsTheHandLarge` |
| R07 | "Learn it in 3 minutes" came back after the lesson was opened | Open "Learn", skip, go home | The offer is gone | by hand |
| R08 | Setup, score, rules and account were old and unclear | Open each, upright, sideways and with large text | Nothing cut off, one main action | `MenusFitSidewaysAndWithLargeText` |
| R09 | Cards did not look or feel real | Look at J, Q, K and 10; pick up a card and swing it | Figures and pips are sharp; the card lifts, leans and throws a shadow | `AFlickOutOfTheHandPlaysTheCard` |
| R10 | A pickup could not be undone | Pick up cards, press Undo | Everything lies as before | `LettingGoOfADraggedCardPlaysIt` |
