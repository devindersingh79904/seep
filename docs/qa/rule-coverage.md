# Rule to test table (SEEP-22)

Rules: [game-rules.md](../game-rules.md). Tests: `tests/Seep.Core.Tests`. Every rule has a test in which the move or state is accepted and one in which it is refused or must not happen. No gaps.

| Rule | Accepted | Refused / must not happen |
|:--|:--|:--|
| 1 Players 2 or 4, seats, partners, turn order | `SeatsGoRoundToTheRightAndPartnersSitOpposite` | `EveryOtherPlayerCountIsRefused`, `WithTwoPlayersNobodyIsAPartner` |
| 1 Normal | `NormalIsOneDealAndTheHigherScoreWins` | `CommandsAtTheWrongTimeChangeNothing` (no next deal) |
| 1, 8 Baazi, lead of 100, under 9 | `BaaziEndsAtALeadOf100OrBelowNine` | the same test: goes on below a lead of 100, and with the under-9 option off |
| 1, 6 Fix House 2 | `FixHouseTwoStopsOnlyAThirdHouse` (raise, add) | the same test: third house |
| 2 Cards, values, points | `CardValuesAndPoints`, `DeckHas52DifferentCardsWorth100Points` | `BadCardTextIsRefused` |
| 2 100 points in every deal | `EveryDealIsWorth100BeforeBonuses`, `BotMatchesAlwaysFinishCleanly` | |
| 3 States | `EventsTellTheWholeStoryInOrder` | `CommandsAtTheWrongTimeChangeNothing`, `ACommandFromInsideAnEventIsRefused` |
| 4 Bid | `EachValueCanBeBidWithItsCard` | `OtherValuesAreRefusedAndChangeNothing`, `OnlyTheBidderBidsAndOnlyOnce` |
| 4 Redeal without a 9 or higher | `WithoutABidTheCardsAreShownAndTheSameDealerDealsAgain` | `ABrokenRandomSourceEndsInsteadOfLoopingForever` |
| 4 Table hidden until the bid | `TheRestIsDealtAfterTheFirstTurn` | `OnlyTheBidderHasCardsBeforeTheBidAndTheTableIsHidden` |
| 4 First turn uses the bid | `FirstTurnMayBuildTheBidHouse`, `FirstTurnMayCaptureOrThrowWithABidCard`, `TheBidNoLongerBindsAfterTheFirstTurn` | `FirstTurnRefusesEverythingElse` |
| 4 Two players, second hands | `TwoPlayersTakeSecondHandsAfterTwelveCardsEachAndTheLooseCardsStay` | |
| 4 48 plays in order | `EveryDealHas48TurnsInOrder` | `CommandsAtTheWrongTimeChangeNothing` |
| 5 Capture | `ACaptureTakesEverySeparateGroup`, `ACaptureTakesTheHouseAndTheGroups`, `GroupsThatShareACardAreAChoice` | `NoCompleteGroupMayBeLeftBehind`, `WrongCardsAreRefused` |
| 5 House never part of a sum | `ACaptureTakesTheHouseAndTheGroups` | `AHouseIsNeverPartOfASum` |
| 5 Throw | `AThrownCardMayLeaveGroupsWorthAHouse` | `ACardIsThrownOnlyWhenItCapturesNothing` |
| 6 Build | `ACardOnItsOwnValueMakesAPakkaHouseAtOnce`, `EveryGroupOfTheSameValueJoinsANewHouse` | `BuildingNeedsTheMatchingCardAfterThePlay`, `HousesAreWorthNineToThirteen`, `ASecondHouseOfTheSameValueCannotBeBuilt` |
| 6 Raise | `AnyoneButTheOwnerMayRaiseAndBecomesTheOnlyOwner`, `RaisingToTheValueOfAnotherHouseJoinsThem`, `ARaisedHouseTakesInLooseCardsOfItsNewValue` | `RaisingIsRefusedForOwnPakkaTooHighOrWithoutTheCard`, `ATableCardCannotBeUsedToRaise` |
| 6 Cement, add | `GroupsAlsoJoinWhenAHouseIsCemented`, `AddingToAPartnersHouseNeedsNoCardAndGivesNoOwnership` | `AddingToAnOpponentsHouseMakesASecondOwnerWhoNeedsTheCard`, `CementingYourOwnHouseWithAMatchingCardNeedsTwo` |
| 6 Owners keep a card | `CementingYourOwnHouseWithAMatchingCardNeedsTwo` | `EveryOwnerKeepsACard`, `ACardNeededForYourHouseCannotGoIntoAnotherOne` |
| 7 Seep 50, first play 25, last play 0 | `SeepsLaterAreWorth50AndTheLastPlayEarnsNothing`, `ASeepOnTheVeryFirstPlayIsWorth25` | `TakingEverythingButOneCardIsNoSeep` |
| 7 Leftovers | `LeftoversGoToTheSideThatCapturedLast` | |
| 8 Next dealer | `TheDealerComesFromTheSideThatIsBehind` | |
| 8 Concede | `ConcedingGivesTheMatchToTheOtherSide` | `CommandsAtTheWrongTimeChangeNothing` |
| 9 Reasons | `TheReasonForAHouseIsGiven`, `EveryRuleSaysWhyAMoveIsRefused` (all four languages) | |
| 5, 6 The legal list | `TheMoveListIsExactlyWhatTheRulesAllow`: the list equals a second, slow implementation written straight from the rules (`SlowRules.cs`) | the same test |
| 10 Fair bots | `ThinkingTimeLooksHuman`, `AHigherLevelWinsMore` | `HiddenCardsNeverChangeWhatABotDoes`, `ABotViewHoldsNoWayBackToTheEngine`, `ABotOnlyLooksOnItsOwnTurn` |
| 11 Checks after every command | `BotMatchesAlwaysFinishCleanly` | `ASaveThatBreaksTheRulesIsNotResumed` |

## Online (`tests/Seep.Server.Tests`)

| Requirement | Tests |
|:--|:--|
| Nobody sees other cards or coins | `NobodyIsSentOtherPeoplesCardsOrCoins` |
| Moves are checked on the server | `WrongCommandsAreRefusedAndChangeNothing`, `ADoubleTapPlaysOnce` |
| Entry, prizes, draw, refund | `EveryKindOfTableIsPlayedToTheEndAndPaid`, `AMatchTakesEveryEntryOrNone`, `SettlingTwicePaysOnce`, `ARefundGivesEverythingBackOnce`, `AMatchThatCannotGoOnIsRefunded` |
| Signup, daily reward, refill | `ANewPlayerStartsWith10000Coins`, `TheDailyStreakGrowsAndStaysAtTheTop`, `AMissedDayStartsTheStreakAgain`, `ARefillNeedsAnEmptyWalletAndTime` |
| Rooms, codes, bots, quick play | `JoiningChecksTheCodeTheSeatsAndTheCoins`, `SeatsBotsAndHostWorkInTheLobby`, `QuickPlayBringsStrangersTogether`, `QuickPlayStartsWithBotsWhenNobodyComes`, `BotTablesAreLimited`, `GuessingCodesIsSlowedDown` |
| Reconnect, leaving, restart | `ABotPlaysForSomebodyWhoIsAwayUntilTheyReturn`, `ALeaverWinsNothingAndABotFinishes`, `AMatchSurvivesARestartOfTheServer` |
| Provable shuffle | `PlayersCanCheckThatTheShuffleWasFixedBeforehand`, `AChangedDeckIsNoticed` |
| Accounts, Facebook, deletion | `AGuestComesBackWithTheSameAccount`, `FacebookKeepsTheCoinsAndWorksOnAnotherPhone`, `ALoginCodeIsWorthlessToAnybodyElse`, `AnAccountCanBeDeletedInTheAppAndOnTheWeb` |
| Notifications | `SomebodyWhoLeftTheAppIsToldOnceThatItIsTheirTurn`, `ServersWithoutFirebaseSendNoNotifications` |
| Block, report | `MessagesReachTheTableUnlessBlocked`, `ReportsAreKeptAndBlockedPeopleAreNotSeatedTogether` |
| Message shape, tracing, pages | `EveryAnswerHasTheSameShape`, `ARequestCanBeFollowedThroughBothLogs`, `CoinHistoryComesInPages` |
