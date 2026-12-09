namespace GoEngine.Core;

// Zobrist keys: one 64-bit key per point and color. The position hash is the XOR of the keys of every stone.
internal sealed class ZobristTable
{
    public const ulong DefaultSeed = 20261209;

    public ZobristTable(ulong[] black, ulong[] white)
    {
        throw new NotImplementedException();
    }

    public static ZobristTable Default => throw new NotImplementedException();

    public int PointCount => throw new NotImplementedException();

    public static ZobristTable FromSeed(ulong seed)
    {
        throw new NotImplementedException();
    }

    public ulong Key(int index, PointState state)
    {
        throw new NotImplementedException();
    }
}
