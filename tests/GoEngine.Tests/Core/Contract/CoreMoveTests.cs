using GoEngine.Core;
using GoEngine.Tests.Scenarios;

namespace GoEngine.Tests.Core.Contract;

// See CoreChainTests for the suites not subclassed yet.
public sealed class CoreMoveTests : MoveContractTests
{
    protected override IGoEngineFactory Factory { get; } = new GoGameFactory();
}
