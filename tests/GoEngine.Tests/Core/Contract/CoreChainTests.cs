using GoEngine.Core;
using GoEngine.Tests.Scenarios;

namespace GoEngine.Tests.Core.Contract;

// Only the Chain, Move and Undo suites run against Core so far: Superko and Score get Core
// subclasses in stages 6 to 8, when Core implements them.
public sealed class CoreChainTests : ChainContractTests
{
    protected override IGoEngineFactory Factory { get; } = new GoGameFactory();
}
