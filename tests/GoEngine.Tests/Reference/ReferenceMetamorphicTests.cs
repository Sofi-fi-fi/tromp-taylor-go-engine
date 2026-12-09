using FsCheck;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Scenarios;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Reference;

public sealed class ReferenceMetamorphicTests : MetamorphicTests
{
    protected override IGoEngineFactory Factory { get; } = new ReferenceEngineFactory();

    // Heavy: 16 Reference games per case, each scored after every step by the Reference's per-point reach.
    [SeededProperty]
    [Trait(TestCategory.Name, TestCategory.Heavy)]
    public override Property RandomGames_UnderEverySymmetry_GiveTransformedResults()
    {
        return base.RandomGames_UnderEverySymmetry_GiveTransformedResults();
    }
}
