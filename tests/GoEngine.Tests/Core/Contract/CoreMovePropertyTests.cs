using GoEngine.Core;
using GoEngine.Tests.Scenarios;

namespace GoEngine.Tests.Core.Contract;

public sealed class CoreMovePropertyTests : MovePropertyTests
{
    protected override IGoEngineFactory Factory { get; } = new GoGameFactory();
}
