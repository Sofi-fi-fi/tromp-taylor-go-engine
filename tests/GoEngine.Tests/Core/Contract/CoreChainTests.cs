using GoEngine.Core;
using GoEngine.Tests.Scenarios;

namespace GoEngine.Tests.Core.Contract;

public sealed class CoreChainTests : ChainContractTests
{
    protected override IGoEngineFactory Factory { get; } = new GoGameFactory();
}
