namespace GoEngine.Sgf;

/// <summary>One SGF property: an identifier with one or more values, compared by value.</summary>
/// <remarks>
/// Values are unescaped text, so <c>\:</c> and a compose <c>:</c> look the same here; compose values are not split.
/// </remarks>
public sealed class SgfProperty : IEquatable<SgfProperty>
{
    /// <param name="identifier">One or more letters <c>A</c>–<c>Z</c>.</param>
    /// <param name="values">At least one value, unescaped.</param>
    /// <exception cref="ArgumentException">The identifier or the values break these rules.</exception>
    public SgfProperty(string identifier, params IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        // The same rule the parser applies, so every property the writer gets can be read back.
        if (identifier.Length == 0 || !identifier.All(char.IsAsciiLetterUpper))
        {
            throw new ArgumentException($"'{identifier}' is not an FF[4] identifier (uppercase letters A-Z).", nameof(identifier));
        }

        Values = SgfLists.Copy(values, nameof(values));
        if (Values.Count == 0)
        {
            throw new ArgumentException("A property needs at least one value.", nameof(values));
        }

        Identifier = identifier;
    }

    /// <summary>The property identifier, such as <c>B</c> or <c>SZ</c>.</summary>
    public string Identifier { get; }

    /// <summary>The values in file order.</summary>
    public IReadOnlyList<string> Values { get; }

    /// <inheritdoc/>
    public bool Equals(SgfProperty? other)
    {
        return other is not null
            && string.Equals(Identifier, other.Identifier, StringComparison.Ordinal)
            && Values.SequenceEqual(other.Values, StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return Equals(obj as SgfProperty);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Identifier, StringComparer.Ordinal);
        foreach (string value in Values)
        {
            hash.Add(value, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }
}
