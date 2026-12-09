namespace GoEngine.Core;

// Zobrist keys: one 64-bit key per point and color. The position hash is the XOR of the keys of every stone,
// so placing or removing a stone changes it with one XOR. Keys are a constructor parameter so that tests can
// pass tables with 1-2-bit keys, where colorings collide on almost every move and the superko check must
// still decide like the Reference. Immutable, so production shares one table between all games.
internal sealed class ZobristTable
{
    // Fixed, not drawn at startup: the design requires full determinism, so every run, and every failure,
    // sees the same keys and hashes. The value itself is arbitrary (the date it was chosen): SplitMix64
    // mixes any seed into well-spread keys.
    public const ulong DefaultSeed = 20261209;

    private readonly ulong[] _black;
    private readonly ulong[] _white;

    public ZobristTable(ulong[] black, ulong[] white)
    {
        ArgumentNullException.ThrowIfNull(black);
        ArgumentNullException.ThrowIfNull(white);
        if (black.Length != white.Length)
        {
            throw new ArgumentException("Black and White need one key per point each.", nameof(white));
        }

        // Copies: a caller writing to its arrays later must not change the hashes of a running game.
        _black = [.. black];
        _white = [.. white];
    }

    public static ZobristTable Default { get; } = FromSeed(DefaultSeed);

    public int PointCount => _black.Length;

    // Keys for the largest board; a smaller board uses the first Size * Size points of the table.
    public static ZobristTable FromSeed(ulong seed)
    {
        int count = RuleSet.MaxSize * RuleSet.MaxSize;
        ulong state = seed;
        ulong[] black = new ulong[count];
        ulong[] white = new ulong[count];
        for (int i = 0; i < count; i++)
        {
            black[i] = SplitMix64(ref state);
            white[i] = SplitMix64(ref state);
        }

        return new ZobristTable(black, white);
    }

    // Empty has key 0, so a point write changes the hash by Key(old) ^ Key(new) whatever the two states are.
    public ulong Key(int index, PointState state)
    {
        return state switch
        {
            PointState.Black => _black[index],
            PointState.White => _white[index],
            _ => 0,
        };
    }

    // SplitMix64 (Steele, Lea, Flood 2014), written out rather than System.Random: its output for a seed is
    // fixed by the algorithm, not by a runtime version. The finalizer is a bijection of the state, and the
    // state never repeats within 2^64 steps, so the keys of one table are all distinct.
    private static ulong SplitMix64(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15;
        ulong z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }
}
