using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Scenarios;

namespace GoEngine.Tests.Reference;

public sealed class ReferenceScoreTests : ScoreContractTests
{
    protected override IGoEngineFactory Factory { get; } = new ReferenceEngineFactory();
}
