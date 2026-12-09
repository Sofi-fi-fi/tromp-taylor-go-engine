namespace GoEngine.Sgf;

public sealed class SgfGameTree
{
    public SgfGameTree(IEnumerable<SgfNode> sequence, params IEnumerable<SgfGameTree> variations)
    {
        throw new NotImplementedException();
    }

    public IReadOnlyList<SgfNode> Sequence => throw new NotImplementedException();

    public IReadOnlyList<SgfGameTree> Variations => throw new NotImplementedException();
}
