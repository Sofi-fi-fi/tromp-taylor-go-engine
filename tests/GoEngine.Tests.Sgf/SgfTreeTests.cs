using GoEngine.Sgf;
using Xunit;
using static GoEngine.Tests.Sgf.Trees;

namespace GoEngine.Tests.Sgf;

public class SgfTreeTests
{
    private const int DeepNesting = 100_000;

    [Fact]
    public void Property_SameIdentifierAndValues_AreEqualWithEqualHashCodes()
    {
        SgfProperty a = P("AB", "aa", "bb");
        SgfProperty b = P("AB", "aa", "bb");

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Theory]
    [InlineData("AW", new[] { "aa", "bb" })]
    [InlineData("AB", new[] { "aa", "bc" })]
    [InlineData("AB", new[] { "bb", "aa" })]
    [InlineData("AB", new[] { "aa" })]
    [InlineData("AB", new[] { "aa", "bb", "cc" })]
    [InlineData("AB", new[] { "AA", "bb" })]
    public void Property_DifferentIdentifierOrValues_AreNotEqual(string identifier, string[] values)
    {
        Assert.NotEqual(P("AB", "aa", "bb"), P(identifier, values));
    }

    [Fact]
    public void Node_SamePropertiesInSameOrder_AreEqualWithEqualHashCodes()
    {
        SgfNode a = N(P("B", "aa"), P("C", "hi"));
        SgfNode b = N(P("B", "aa"), P("C", "hi"));

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Node_EmptyNodes_AreEqual()
    {
        Assert.Equal(N(), N());
        Assert.Equal(N().GetHashCode(), N().GetHashCode());
    }

    [Fact]
    public void Node_PropertyOrder_Matters()
    {
        Assert.NotEqual(N(P("B", "aa"), P("C", "hi")), N(P("C", "hi"), P("B", "aa")));
    }

    [Fact]
    public void Node_DifferentProperties_AreNotEqual()
    {
        Assert.NotEqual(N(P("B", "aa")), N(P("B", "ab")));
        Assert.NotEqual(N(P("B", "aa")), N(P("B", "aa"), P("C", "x")));
        Assert.NotEqual(N(P("B", "aa")), N());
    }

    [Fact]
    public void GameTree_SameSequenceAndVariations_AreEqualWithEqualHashCodes()
    {
        SgfGameTree a = T([N(P("A", "1"))], T([N(P("B", "2"))]), T([N(P("C", "3"))], T([N(P("D", "4"))])));
        SgfGameTree b = T([N(P("A", "1"))], T([N(P("B", "2"))]), T([N(P("C", "3"))], T([N(P("D", "4"))])));

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void GameTree_DifferentSequence_AreNotEqual()
    {
        Assert.NotEqual(T([N(P("A", "1"))]), T([N(P("A", "2"))]));
        Assert.NotEqual(T([N(P("A", "1"))]), T([N(P("A", "1")), N()]));
    }

    [Fact]
    public void GameTree_VariationOrder_Matters()
    {
        Assert.NotEqual(
            T([N()], T([N(P("B", "2"))]), T([N(P("C", "3"))])),
            T([N()], T([N(P("C", "3"))]), T([N(P("B", "2"))])));
    }

    [Fact]
    public void GameTree_DifferenceInDeepVariation_AreNotEqual()
    {
        Assert.NotEqual(
            T([N()], T([N()], T([N(P("C", "3"))]))),
            T([N()], T([N()], T([N(P("C", "4"))]))));
    }

    [Fact]
    public void GameTree_MissingVariation_AreNotEqual()
    {
        Assert.NotEqual(T([N()], T([N()]), T([N()])), T([N()], T([N()])));
        Assert.NotEqual(T([N()], T([N()])), T([N()]));
    }

    [Fact]
    public void GameTree_VariationVersusLongerSequence_AreNotEqual()
    {
        Assert.NotEqual(T([N(P("A", "1"))], T([N(P("B", "2"))])), T([N(P("A", "1")), N(P("B", "2"))]));
    }

    [Fact]
    public void Collection_SameGameTrees_AreEqualWithEqualHashCodes()
    {
        SgfCollection a = new(T([N(P("A", "1"))]), T([N(P("B", "2"))]));
        SgfCollection b = new(T([N(P("A", "1"))]), T([N(P("B", "2"))]));

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Collection_DifferentGameTrees_AreNotEqual()
    {
        Assert.NotEqual(new SgfCollection(T([N(P("A", "1"))])), new SgfCollection(T([N(P("A", "2"))])));
        Assert.NotEqual(
            new SgfCollection(T([N(P("A", "1"))]), T([N(P("B", "2"))])),
            new SgfCollection(T([N(P("B", "2"))]), T([N(P("A", "1"))])));
        Assert.NotEqual(
            new SgfCollection(T([N(P("A", "1"))])),
            new SgfCollection(T([N(P("A", "1"))]), T([N(P("A", "1"))])));
    }

    [Fact]
    public void Equals_NullOrOtherType_IsFalse()
    {
        Assert.False(P("A", "1").Equals(null));
        Assert.False(N().Equals(null));
        Assert.False(T([N()]).Equals(null));
        Assert.False(new SgfCollection(T([N()])).Equals(null));
        Assert.False(N().Equals(T([N()])));
        Assert.False(P("A", "1").Equals("A[1]"));
    }

    [Fact]
    public void Equals_TypedOverloadAgreesWithObjectOverload()
    {
        SgfGameTree tree = T([N(P("A", "1"))]);

        Assert.True(tree.Equals(T([N(P("A", "1"))])));
        Assert.True(P("A", "1").Equals(P("A", "1")));
        Assert.True(N(P("A", "1")).Equals(N(P("A", "1"))));
        Assert.True(new SgfCollection(tree).Equals(new SgfCollection(T([N(P("A", "1"))]))));
        Assert.False(tree.Equals((SgfGameTree?)null));
    }

    [Fact]
    public void Equals_ObjectOverload_ComparesPropertiesAndNodesByValue()
    {
        Assert.True(P("A", "1").Equals((object)P("A", "1")));
        Assert.False(P("A", "1").Equals((object)P("A", "2")));
        Assert.True(N(P("A", "1")).Equals((object)N(P("A", "1"))));
        Assert.False(N(P("A", "1")).Equals((object)N(P("A", "2"))));
    }

    [Fact]
    public void Equals_ObjectOverload_ComparesGameTreesAndCollectionsByValue()
    {
        SgfGameTree tree = T([N(P("A", "1"))], T([N()]));

        Assert.True(tree.Equals((object)T([N(P("A", "1"))], T([N()]))));
        Assert.False(tree.Equals((object)T([N(P("A", "2"))], T([N()]))));
        Assert.False(tree.Equals((object)N()));
        Assert.True(new SgfCollection(tree).Equals((object)new SgfCollection(T([N(P("A", "1"))], T([N()])))));
        Assert.False(new SgfCollection(tree).Equals((object)tree));
    }

    [Fact]
    public void GameTree_SharedSubtrees_AreEqual()
    {
        SgfGameTree shared = T([N(P("B", "2"))], T([N(P("C", "3"))]));

        Assert.True(shared.Equals(shared));
        Assert.True(T([N(P("A", "1"))], shared, T([N()])).Equals(T([N(P("A", "1"))], shared, T([N()]))));
        Assert.False(T([N(P("A", "1"))], shared, T([N()])).Equals(T([N(P("A", "1"))], shared, T([N(P("D", "4"))]))));
    }

    [Fact]
    public void Equality_DeeplyNestedTrees_ComparesAndHashesWithoutOverflowingTheStack()
    {
        SgfGameTree a = Nested(DeepNesting);
        SgfGameTree b = Nested(DeepNesting);

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.False(a.Equals(Nested(DeepNesting, leafValue: "y")));
        Assert.False(a.Equals(Nested(DeepNesting - 1)));
    }

    [Fact]
    public void Constructors_CopyTheirInput()
    {
        var values = new List<string> { "aa" };
        var properties = new List<SgfProperty> { P("B", "aa") };
        var sequence = new List<SgfNode> { N() };
        var variations = new List<SgfGameTree> { T([N()]) };
        var trees = new List<SgfGameTree> { T([N()]) };

        SgfProperty property = new("AB", values);
        SgfNode node = new(properties);
        SgfGameTree tree = new(sequence, variations);
        SgfCollection collection = new(trees);
        values.Add("bb");
        properties.Add(P("W", "bb"));
        sequence.Add(N());
        variations.Add(T([N()]));
        trees.Add(T([N()]));

        Assert.Single(property.Values);
        Assert.Single(node.Properties);
        Assert.Single(tree.Sequence);
        Assert.Single(tree.Variations);
        Assert.Single(collection.GameTrees);
    }

    // Catches: a copy that keeps an array argument as it is and copies only other lists.
    [Fact]
    public void Constructors_CopyArrayInput()
    {
        string[] values = ["aa"];
        SgfProperty[] properties = [P("B", "aa")];
        SgfNode[] sequence = [N()];
        SgfGameTree[] variations = [T([N()])];
        SgfGameTree[] trees = [T([N()])];

        SgfProperty property = new("AB", values);
        SgfNode node = new(properties);
        SgfGameTree tree = new(sequence, variations);
        SgfCollection collection = new(trees);
        values[0] = "bb";
        properties[0] = P("W", "bb");
        sequence[0] = N(P("C", "x"));
        variations[0] = T([N(P("C", "x"))]);
        trees[0] = T([N(P("C", "x"))]);

        Assert.Equal(["aa"], property.Values);
        Assert.Equal([P("B", "aa")], node.Properties);
        Assert.Equal([N()], tree.Sequence);
        Assert.Equal([T([N()])], tree.Variations);
        Assert.Equal([T([N()])], collection.GameTrees);
    }

    [Fact]
    public void Lists_CannotBeModifiedThroughACast()
    {
        SgfProperty property = P("AB", "aa");

        Assert.ThrowsAny<NotSupportedException>(() => ((IList<string>)property.Values)[0] = "bb");
    }

    [Theory]
    [InlineData("")]
    [InlineData("b")]
    [InlineData("Ab")]
    [InlineData("A1")]
    [InlineData("A B")]
    [InlineData("Ä")]
    public void Property_IdentifierNotUppercaseLetters_Throws(string identifier)
    {
        Assert.Throws<ArgumentException>(() => P(identifier, "x"));
    }

    [Fact]
    public void Property_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new SgfProperty(null!, "x"));
        Assert.Throws<ArgumentNullException>(() => new SgfProperty("A", (IEnumerable<string>)null!));
        Assert.Throws<ArgumentNullException>(() => new SgfProperty("A", "x", null!));
    }

    [Fact]
    public void Property_NullAsFirstValue_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new SgfProperty("A", null!, "x"));
    }

    [Fact]
    public void Property_NullValueList_NamesTheParameter()
    {
        // Catches: a missing guard, after which ToArray reports its own parameter "source".
        ArgumentNullException error = Assert.Throws<ArgumentNullException>(() => new SgfProperty("A", (IEnumerable<string>)null!));

        Assert.Equal("values", error.ParamName);
    }

    [Fact]
    public void Property_WithoutValues_Throws()
    {
        Assert.Throws<ArgumentException>(() => P("A"));
    }

    [Fact]
    public void Node_DuplicateIdentifier_Throws()
    {
        Assert.Throws<ArgumentException>(() => N(P("B", "aa"), P("W", "bb"), P("B", "cc")));
    }

    [Fact]
    public void Node_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new SgfNode((IEnumerable<SgfProperty>)null!));
        Assert.Throws<ArgumentNullException>(() => new SgfNode(P("A", "1"), null!));
    }

    [Fact]
    public void GameTree_EmptySequence_Throws()
    {
        Assert.Throws<ArgumentException>(() => T([]));
    }

    [Fact]
    public void GameTree_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new SgfGameTree(null!));
        Assert.Throws<ArgumentNullException>(() => new SgfGameTree([N()], (IEnumerable<SgfGameTree>)null!));
        Assert.Throws<ArgumentNullException>(() => new SgfGameTree([N(), null!]));
        Assert.Throws<ArgumentNullException>(() => new SgfGameTree([N()], T([N()]), null!));
    }

    [Fact]
    public void Collection_WithoutGameTrees_Throws()
    {
        Assert.Throws<ArgumentException>(() => new SgfCollection());
    }

    [Fact]
    public void Collection_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new SgfCollection((IEnumerable<SgfGameTree>)null!));
        Assert.Throws<ArgumentNullException>(() => new SgfCollection(T([N()]), null!));
    }
}
