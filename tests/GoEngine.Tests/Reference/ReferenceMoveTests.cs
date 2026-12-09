using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Scenarios;

namespace GoEngine.Tests.Reference;

public sealed class ReferenceMoveTests : MoveContractTests
{
    protected override IGoEngineFactory Factory { get; } = new ReferenceEngineFactory();
}
