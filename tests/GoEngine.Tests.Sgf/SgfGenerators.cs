using FsCheck;
using FsCheck.Fluent;
using GoEngine.Sgf;

namespace GoEngine.Tests.Sgf;

internal static class SgfGenerators
{
    public const int MaxDepth = 5;

    // Pieces of values: the characters the writer must escape, SGF punctuation it must not,
    // every line-break form, and a non-ASCII letter.
    private static readonly string[] ValuePieces =
        ["a", "Z", "0", " ", "\t", "é", "\\", "]", "[", ";", "(", ")", ":", "\n", "\r", "\r\n", "\n\r"];

    public static Gen<string> Value =>
        from length in Gen.Choose(0, 6)
        from pieces in Gen.Elements(ValuePieces).ArrayOf(length)
        select string.Concat(pieces);

    // Few letters, so nodes often draw an identifier twice and the generator has to drop the repeat.
    public static Gen<string> Identifier =>
        from length in Gen.Choose(1, 2)
        from letters in Gen.Elements('A', 'B', 'C', 'W').ArrayOf(length)
        select new string(letters);

    public static Gen<SgfProperty> Property =>
        from identifier in Identifier
        from count in Gen.Choose(1, 3)
        from values in Value.ArrayOf(count)
        select new SgfProperty(identifier, values);

    public static Gen<SgfNode> Node =>
        from count in Gen.Choose(0, 4)
        from properties in Property.ArrayOf(count)
        select new SgfNode(properties.DistinctBy(p => p.Identifier));

    public static Gen<SgfCollection> Collection =>
        from count in Gen.Choose(1, 3)
        from trees in Gen.Choose(0, MaxDepth).SelectMany(Tree).ArrayOf(count)
        select new SgfCollection(trees);

    // depth: how many more levels of variations may follow below this tree.
    public static Gen<SgfGameTree> Tree(int depth)
    {
        return
            from length in Gen.Choose(1, 3)
            from sequence in Node.ArrayOf(length)
            from count in depth == 0 ? Gen.Constant(0) : Gen.Choose(0, 3)
            from variations in count == 0 ? Gen.Constant(Array.Empty<SgfGameTree>()) : Tree(depth - 1).ArrayOf(count)
            select new SgfGameTree(sequence, variations);
    }

    public static int Nesting(SgfGameTree root)
    {
        int deepest = 0;
        var pending = new Stack<(SgfGameTree Tree, int Level)>();
        pending.Push((root, 1));
        while (pending.Count > 0)
        {
            (SgfGameTree tree, int level) = pending.Pop();
            deepest = Math.Max(deepest, level);
            foreach (SgfGameTree variation in tree.Variations)
            {
                pending.Push((variation, level + 1));
            }
        }

        return deepest;
    }

    public static IEnumerable<SgfGameTree> AllTrees(SgfCollection collection)
    {
        var pending = new Stack<SgfGameTree>(collection.GameTrees);
        while (pending.Count > 0)
        {
            SgfGameTree tree = pending.Pop();
            yield return tree;
            foreach (SgfGameTree variation in tree.Variations)
            {
                pending.Push(variation);
            }
        }
    }
}
