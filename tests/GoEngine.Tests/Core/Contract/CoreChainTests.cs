using GoEngine.Core;
using GoEngine.Tests.Scenarios;

namespace GoEngine.Tests.Core.Contract;

// Every suite but Score runs against Core so far: Score gets a Core subclass once Core implements
// area scoring.
public sealed class CoreChainTests : ChainContractTests
{
    protected override IGoEngineFactory Factory { get; } = new GoGameFactory();
}
