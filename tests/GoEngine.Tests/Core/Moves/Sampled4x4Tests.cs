using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Core.Moves;

// Random 4x4 colorings through LoadedPositionCheck, with suicide forbidden and allowed; the fast-suite sample of
// the 4x4 enumeration. A coloring both engines refuse counts as a passed case, so the guard below sees the
// same number of codes.
public class Sampled4x4Tests(ITestOutputHelper output)
{
    private const int Size = 4;

    [SeededProperty]
    public Property RandomColoring_EveryMoveMatchesReference()
    {
        return Prop.ForAll(Arb.From(Codes()), code =>
        {
            foreach (bool allowSuicide in new[] { false, true })
            {
                Check(code, allowSuicide, null);
            }
        });
    }

    // The property must meet legal colorings and the moves that order captures before suicide. Same generator,
    // seed and count as the property.
    [Fact]
    public void Sample_MeetsLegalColoringsCapturesAndSuicide()
    {
        Rnd seed = new(SeededPropertyAttribute.Seed, SeededPropertyAttribute.Gamma);
        int[] codes = Codes().Sample(SeededPropertyAttribute.DefaultMaxTest, seed, 0);
        int legal = 0;
        int captures = 0;
        int suicides = 0;
        foreach (int code in codes)
        {
            foreach (bool allowSuicide in new[] { false, true })
            {
                if (Check(code, allowSuicide, result =>
                    {
                        captures += result.IsOk && result.Captured > 0 ? 1 : 0;
                        suicides += result.Status == MoveStatus.Suicide ? 1 : 0;
                    }) && !allowSuicide)
                {
                    legal++;
                }
            }
        }

        output.WriteLine($"{codes.Length} codes, {legal} legal; accepted captures {captures}, Suicide {suicides}.");
        Assert.True(legal >= codes.Length / 3 && captures > 0 && suicides > 0, $"Legal {legal}, captures {captures}, Suicide {suicides}.");
    }

    private static Gen<int> Codes()
    {
        return Gen.Choose(0, ColoringEnumeration.Count(Size) - 1);
    }

    private static bool Check(int code, bool allowSuicide, Action<MoveResult>? observe)
    {
        PointState[] coloring = new PointState[Size * Size];
        ColoringEnumeration.Decode(code, coloring);
        PositionSnapshot position = new(Size, coloring, Color.Black, 0, 0, 0);
        RuleSet rules = RuleSet.CreateForTests(Size, allowSuicide: allowSuicide);
        return LoadedPositionCheck.Compare(new ReferenceEngineFactory(), new GoGameFactory(), rules, position, observe);
    }
}
