namespace GoEngine.Sgf;

/// <summary>The game trees of one SGF file, compared by value.</summary>
public sealed class SgfCollection : IEquatable<SgfCollection>
{
    /// <param name="gameTrees">At least one game tree.</param>
    /// <exception cref="ArgumentException">There is no game tree.</exception>
    public SgfCollection(params IEnumerable<SgfGameTree> gameTrees)
    {
        GameTrees = SgfLists.Copy(gameTrees, nameof(gameTrees));
        // FF[4] grammar: Collection = GameTree+.
        if (GameTrees.Count == 0)
        {
            throw new ArgumentException("A collection needs at least one game tree.", nameof(gameTrees));
        }
    }

    /// <summary>The game trees in file order.</summary>
    public IReadOnlyList<SgfGameTree> GameTrees { get; }

    /// <inheritdoc/>
    public bool Equals(SgfCollection? other)
    {
        return other is not null && GameTrees.SequenceEqual(other.GameTrees);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return Equals(obj as SgfCollection);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (SgfGameTree tree in GameTrees)
        {
            hash.Add(tree);
        }

        return hash.ToHashCode();
    }
}
