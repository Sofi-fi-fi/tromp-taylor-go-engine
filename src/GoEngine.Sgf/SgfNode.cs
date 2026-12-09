namespace GoEngine.Sgf;

/// <summary>One SGF node: its properties in file order, compared by value.</summary>
public sealed class SgfNode : IEquatable<SgfNode>
{
    /// <param name="properties">Properties with distinct identifiers; may be empty.</param>
    /// <exception cref="ArgumentException">Two properties share an identifier.</exception>
    public SgfNode(params IEnumerable<SgfProperty> properties)
    {
        Properties = SgfLists.Copy(properties, nameof(properties));
        // FF[4]: "only one of each property is allowed per node".
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (SgfProperty property in Properties)
        {
            if (!seen.Add(property.Identifier))
            {
                throw new ArgumentException($"Property {property.Identifier} appears twice in one node.", nameof(properties));
            }
        }
    }

    /// <summary>The properties in file order.</summary>
    public IReadOnlyList<SgfProperty> Properties { get; }

    /// <inheritdoc/>
    public bool Equals(SgfNode? other)
    {
        return other is not null && Properties.SequenceEqual(other.Properties);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return Equals(obj as SgfNode);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (SgfProperty property in Properties)
        {
            hash.Add(property);
        }

        return hash.ToHashCode();
    }
}
