using GoEngine.Sgf;

namespace GoEngine.Tests.Sgf;

// Short builders so expected trees read like the SGF text they stand for.
internal static class Trees
{
    public static SgfProperty P(string identifier, params string[] values)
    {
        return new SgfProperty(identifier, values);
    }

    public static SgfNode N(params SgfProperty[] properties)
    {
        return new SgfNode(properties);
    }

    public static SgfGameTree T(SgfNode[] sequence, params SgfGameTree[] variations)
    {
        return new SgfGameTree(sequence, variations);
    }

    // A chain of nested trees "(;A[x](;A[x](...)))", built bottom-up without recursion.
    public static SgfGameTree Nested(int depth, string leafValue = "x")
    {
        SgfGameTree tree = T([N(P("A", leafValue))]);
        for (int i = 1; i < depth; i++)
        {
            tree = T([N(P("A", "x"))], tree);
        }

        return tree;
    }

    public static int Depth(SgfGameTree tree)
    {
        int depth = 1;
        while (tree.Variations.Count > 0)
        {
            tree = tree.Variations[0];
            depth++;
        }

        return depth;
    }
}
