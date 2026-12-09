# Bug-lab results

Calibration patches check the runner and do not count toward the design doc §6 defects (see buglab/README.md).

| Patch | Result | Tests run | Failing tests | Commit | Date |
| :---- | :---- | :---- | :---- | :---- | :---- |
| 00-tracker-casts-colour (calibration) | CAUGHT | 416 (full) | 2: GoEngine.Tests.Core.Groups.GroupTrackerPlacementTests.PlacingUndefinedColour_Throws_AndLeavesTrackerUnchanged(colour: 3); GoEngine.Tests.Core.Groups.GroupTrackerPlacementTests.PlacingUndefinedColour_Throws_AndLeavesTrackerUnchanged(colour: 0) | c720e13 | 2026-12-04 |
| 01-suicide-before-captures | CAUGHT | 632 (full) | 10: GoEngine.Tests.Core.Moves.MoveResolverTests.CaptureFreesMergedOwnChain; GoEngine.Tests.Core.Moves.MoveResolverTests.CaptureBeforeSuicide(allowSuicide: False, color: White); GoEngine.Tests.Core.Moves.MoveResolverTests.CaptureBeforeSuicide(allowSuicide: False, color: Black) | 1013193+dirty | 2026-12-09 |
| 12-merge-skips-one-neighbour | CAUGHT | 632 (full) | 17: GoEngine.Tests.Core.Contract.CoreMovePropertyTests.ReachedPosition_LoadsIntoEquivalentEngine; GoEngine.Tests.Core.Contract.CoreMoveTests.MoveJoiningChainsOnAllFourSides_MergesThemIntoOneChain; GoEngine.Tests.Core.Contract.CoreMovePropertyTests.RandomGames_KeepMoveInvariants | 1013193+dirty | 2026-12-09 |
| 13-captured-counted-per-chain | CAUGHT | 632 (full) | 10: GoEngine.Tests.Core.Contract.CoreMoveTests.Capture_AddsCapturedToOpponentRemovedCounter(mover: Black, black: 4, white: 9); GoEngine.Tests.Core.Moves.MoveResolverTests.ChainTouchingStoneFromTwoSides_IsCapturedOnce; GoEngine.Tests.Core.Contract.CoreMovePropertyTests.ReachedPosition_LoadsIntoEquivalentEngine | 1013193+dirty | 2026-12-09 |
