# Bug-lab results

Calibration patches check the runner and do not count toward the design doc §6 defects (see buglab/README.md).

| Patch | Result | Tests run | Failing tests | Commit | Date |
| :---- | :---- | :---- | :---- | :---- | :---- |
| 00-tracker-casts-colour (calibration) | CAUGHT | 657 (full) | 2: GoEngine.Tests.Core.Chains.ChainTrackerPlacementTests.PlacingUndefinedColor_Throws_AndLeavesTrackerUnchanged(color: 3); GoEngine.Tests.Core.Chains.ChainTrackerPlacementTests.PlacingUndefinedColor_Throws_AndLeavesTrackerUnchanged(color: 0) | 2f19ffd | 2026-12-09 |
| 01-suicide-before-captures | CAUGHT | 657 (full) | 10: GoEngine.Tests.Core.Moves.MoveResolverTests.CaptureBeforeSuicide(allowSuicide: False, color: White); GoEngine.Tests.Core.Contract.CoreMoveTests.CaptureFreesMergedOwnChain_MoveStands; GoEngine.Tests.Core.Moves.MoveResolverTests.CaptureFreesMergedOwnChain | 2f19ffd | 2026-12-09 |
| 12-merge-skips-one-neighbour | CAUGHT | 657 (full) | 17: GoEngine.Tests.Core.Chains.ChainTrackerPlacementTests.Merge_RootIsTheLargerChainsRoot_WhenItsSizeCameFromEarlierMerges; GoEngine.Tests.Core.Chains.ChainTrackerPlacementTests.MergedChain_MembersAreWalkedFromEveryStone; GoEngine.Tests.Core.Chains.ChainDifferentialTests.Every3x3Coloring_ChainsAndLibertiesMatchReference | 2f19ffd | 2026-12-09 |
| 13-captured-counted-per-chain | CAUGHT | 657 (full) | 12: GoEngine.Tests.Core.Contract.CoreMovePropertyTests.ReachedPosition_LoadsIntoEquivalentEngine; GoEngine.Tests.Core.Contract.CoreMovePropertyTests.RandomGames_KeepMoveInvariants; GoEngine.Tests.Core.Moves.Exhaustive3x3Tests.EveryMoveOnEveryLegalColoring_MatchesReference | 2f19ffd | 2026-12-09 |
