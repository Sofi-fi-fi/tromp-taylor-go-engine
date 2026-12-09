namespace GoEngine.Sgf;

/// <summary>An SGF game tree: a sequence of nodes followed by its variations, compared by value.</summary>
/// <remarks>
/// Equality and hash code walk the tree with an explicit stack, not recursion: a deeply nested file
/// would otherwise overflow the stack, and a StackOverflowException cannot be caught.
/// </remarks>
public sealed class SgfGameTree : IEquatable<SgfGameTree>
{
    /// <param name="sequence">At least one node.</param>
    /// <param name="variations">Subtrees in file order; the first is the main line.</param>
    /// <exception cref="ArgumentException">The sequence is empty.</exception>
    public SgfGameTree(IEnumerable<SgfNode> sequence, params IEnumerable<SgfGameTree> variations)
    {
        Sequence = SgfLists.Copy(sequence, nameof(sequence));
        // FF[4] grammar: Sequence = Node+; a tree without a node cannot be written.
        if (Sequence.Count == 0)
        {
            throw new ArgumentException("A game tree needs at least one node.", nameof(sequence));
        }

        Variations = SgfLists.Copy(variations, nameof(variations));
    }

    /// <summary>The nodes before the first branch.</summary>
    public IReadOnlyList<SgfNode> Sequence { get; }

    /// <summary>The variations in file order.</summary>
    public IReadOnlyList<SgfGameTree> Variations { get; }

    /// <inheritdoc/>
    public bool Equals(SgfGameTree? other)
    {
        if (other is null)
        {
            return false;
        }

        var pending = new Stack<(SgfGameTree Left, SgfGameTree Right)>();
        pending.Push((this, other));
        while (pending.Count > 0)
        {
            (SgfGameTree left, SgfGameTree right) = pending.Pop();
            if (ReferenceEquals(left, right))
            {
                continue;
            }

            if (left.Variations.Count != right.Variations.Count || !left.Sequence.SequenceEqual(right.Sequence))
            {
                return false;
            }

            for (int i = 0; i < left.Variations.Count; i++)
            {
                pending.Push((left.Variations[i], right.Variations[i]));
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return Equals(obj as SgfGameTree);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        // Pre-order walk; the counts keep "a variation" and "a longer sequence" apart.
        var hash = new HashCode();
        var pending = new Stack<SgfGameTree>();
        pending.Push(this);
        while (pending.Count > 0)
        {
            SgfGameTree tree = pending.Pop();
            hash.Add(tree.Sequence.Count);
            foreach (SgfNode node in tree.Sequence)
            {
                hash.Add(node);
            }

            hash.Add(tree.Variations.Count);
            for (int i = tree.Variations.Count - 1; i >= 0; i--)
            {
                pending.Push(tree.Variations[i]);
            }
        }

        return hash.ToHashCode();
    }
}
