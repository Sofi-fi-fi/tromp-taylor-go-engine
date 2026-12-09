using GoEngine.Core;
using GoEngine.Tests.Scenarios;

namespace GoEngine.Tests.Core.Contract;

// Only the Chain, Move and Undo suites run against Core so far: Superko and Score get Core
// subclasses once Core implements positional superko and area scoring.
public sealed class CoreChainTests : ChainContractTests
{
    protected override IGoEngineFactory Factory { get; } = new GoGameFactory();
}
