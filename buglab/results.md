# Bug-lab results

Calibration patches check the runner and do not count toward the design doc §6 defects (see buglab/README.md).

| Patch | Result | Tests run | Failing tests | Commit | Date |
| :---- | :---- | :---- | :---- | :---- | :---- |
| 00-tracker-casts-colour (calibration) | CAUGHT | 416 (full) | 2: GoEngine.Tests.Core.Groups.GroupTrackerPlacementTests.PlacingUndefinedColour_Throws_AndLeavesTrackerUnchanged(colour: 3); GoEngine.Tests.Core.Groups.GroupTrackerPlacementTests.PlacingUndefinedColour_Throws_AndLeavesTrackerUnchanged(colour: 0) | c720e13 | 2026-12-04 |
